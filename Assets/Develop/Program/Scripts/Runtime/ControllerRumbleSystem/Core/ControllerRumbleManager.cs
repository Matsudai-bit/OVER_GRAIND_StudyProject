using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

namespace ControllerRumbleSystem
{
    /// <summary>振動再生、ユーザー設定、Timelineの最終出力を管理します。</summary>
    [DisallowMultipleComponent]
    [DefaultExecutionOrder(1000)]
    public sealed class ControllerRumbleManager : MonoBehaviour
    {
        /// <summary>ゲーム全体の振動管理者を取得します。</summary>
        public static ControllerRumbleManager Instance { get; private set; }

        [Header("振動設定")]
        [SerializeField] private ControllerRumbleBlendMode m_blendMode = ControllerRumbleBlendMode.PRIORITY;
        [SerializeField] private bool m_pauseWithTimeScale = true;
        [SerializeField] private bool m_stopOnSceneChange = true;
        [Header("3D振動の受信位置（プレイヤー）")]
        [SerializeField] private Transform m_listener;
        [Header("振動要求イベント（任意）")]
        [SerializeField] private ControllerRumbleRequestEvent m_requestEvent;

        // スクリプトによる再生とTimelineの当フレーム入力を分けて管理します。
        private readonly List<ControllerRumbleInstance> m_instances = new List<ControllerRumbleInstance>();
        private readonly Dictionary<object, List<ControllerRumbleTimelineSample>> m_timelineInputs =
            new Dictionary<object, List<ControllerRumbleTimelineSample>>();
        private readonly ControllerRumbleMixer m_mixer = new ControllerRumbleMixer();
        private readonly ControllerRumbleOutput m_output = new ControllerRumbleOutput();
        private ControllerRumbleSettings m_settings;
        private Gamepad m_boundGamepad;
        private bool m_isPaused;
        private bool m_hasFocus = true;
        private bool m_isApplicationPaused;
        private bool m_isSubscribed;

        /// <summary>振動設定を取得します。変更はManagerのAPIから行います。</summary>
        public ControllerRumbleSettings Settings => m_settings;
        /// <summary>現在の受信位置を取得します。</summary>
        public Transform Listener => m_listener;
        /// <summary>明示的なポーズ状態を取得します。</summary>
        public bool IsPaused => m_isPaused;

        private bool CanOutput => isActiveAndEnabled && m_settings != null && m_settings.IsEnabled &&
            !m_isPaused && m_hasFocus && !m_isApplicationPaused &&
            (!m_pauseWithTimeScale || Time.timeScale > 0f);

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            DontDestroyOnLoad(gameObject);
            m_settings = new ControllerRumbleSettings();
            m_hasFocus = Application.isFocused;
        }

        private void OnEnable()
        {
            if (Instance != this || m_isSubscribed) return;
            if (m_requestEvent != null) m_requestEvent.OnRequested += OnRequested;
            SceneManager.activeSceneChanged += OnSceneChanged;
            InputSystem.onDeviceChange += m_output.OnDeviceChange;
            m_isSubscribed = true;
        }

        private void OnDisable()
        {
            if (Instance != this) return;
            if (m_isSubscribed)
            {
                if (m_requestEvent != null) m_requestEvent.OnRequested -= OnRequested;
                SceneManager.activeSceneChanged -= OnSceneChanged;
                InputSystem.onDeviceChange -= m_output.OnDeviceChange;
                m_isSubscribed = false;
            }
            StopAll();
            m_settings?.Save();
        }

        private void OnDestroy()
        {
            if (Instance != this) return;
            StopAll();
            Instance = null;
        }

        private void OnApplicationQuit()
        {
            if (Instance != this) return;
            StopAll();
            m_settings?.Save();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            m_hasFocus = hasFocus;
            if (!hasFocus && Instance == this) StopAll();
        }

        private void OnApplicationPause(bool isPaused)
        {
            m_isApplicationPaused = isPaused;
            if (isPaused && Instance == this) StopAll();
        }

        private void OnSceneChanged(Scene current, Scene next)
        {
            if (m_stopOnSceneChange) StopAll();
        }

        private void OnRequested(ControllerRumbleRequest request) => Play(request);

        /// <summary>2D振動を再生します。</summary>
        public ControllerRumbleHandle Play2D(ControllerRumblePreset preset,
            bool? loopOverride = null, float strengthMultiplier = 1f)
            => Play(ControllerRumbleRequest.Create2D(preset, loopOverride, strengthMultiplier));

        /// <summary>指定座標から距離減衰付き振動を再生します。</summary>
        public ControllerRumbleHandle Play3DAtPosition(ControllerRumblePreset preset, Vector3 position,
            bool? loopOverride = null, float strengthMultiplier = 1f)
            => Play(ControllerRumbleRequest.Create3DAtPosition(preset, position, loopOverride, strengthMultiplier));

        /// <summary>指定Transformに追従する振動を再生します。</summary>
        public ControllerRumbleHandle Play3DFollowing(ControllerRumblePreset preset, Transform target,
            bool? loopOverride = null, float strengthMultiplier = 1f)
            => Play(ControllerRumbleRequest.Create3DFollowing(preset, target, loopOverride, strengthMultiplier));

        /// <summary>指定の振動要求を登録します。</summary>
        /// <param name="request">振動再生情報。</param>
        /// <returns>個別操作ハンドル。受付できない場合はnull。</returns>
        public ControllerRumbleHandle Play(ControllerRumbleRequest request)
        {
            if (Instance != this || !CanOutput || request.Preset == null || request.Preset.Pattern == null)
                return null;
            if (request.Space == ControllerRumbleSpace.FOLLOW_TARGET && request.Target == null)
                return null;
            ControllerRumbleInstance instance = new ControllerRumbleInstance(request);
            m_instances.Add(instance);
            return new ControllerRumbleHandle(instance);
        }

        /// <summary>UnityEventからプリセットを2D再生します。</summary>
        public void Play2DFromEvent(ControllerRumblePreset preset) => Play2D(preset);

        /// <summary>3D振動の受信位置を設定します。</summary>
        public void SetListener(Transform listener) => m_listener = listener;

        /// <summary>出力先を固定します。nullでGamepad.currentに戻します。</summary>
        public void SetGamepad(Gamepad gamepad)
        {
            if (Instance != this) return;
            m_output.Reset();
            m_boundGamepad = gamepad;
        }

        /// <summary>振動機能を有効化または無効化します。</summary>
        public void SetEnabled(bool isEnabled)
        {
            if (Instance != this || m_settings == null) return;
            m_settings.SetEnabled(isEnabled);
            if (!isEnabled) StopAll();
        }

        /// <summary>全体の振動強度を設定します。</summary>
        public void SetMasterStrength(float strength)
        {
            if (Instance != this || m_settings == null) return;
            m_settings.SetMasterStrength(strength);
            if (m_settings.MasterStrength <= 0f) m_output.Reset();
        }

        /// <summary>設定を保存します。オプション画面確定時に呼び出します。</summary>
        public void SaveSettings() => m_settings?.Save();

        /// <summary>振動の合成方式を変更します。</summary>
        public void SetBlendMode(ControllerRumbleBlendMode mode) => m_blendMode = mode;

        /// <summary>スクリプト再生を一時停止・再開します。</summary>
        /// <param name="isPaused">trueで停止、falseで再開。</param>
        public void SetPaused(bool isPaused)
        {
            if (Instance != this) return;
            m_isPaused = isPaused;
            if (isPaused)
            {
                m_timelineInputs.Clear();
                m_output.Reset();
            }
        }

        /// <summary>指定Transformに追従する振動を停止します。</summary>
        public void Stop3DFollowing(Transform target)
        {
            if (target == null) return;
            foreach (ControllerRumbleInstance instance in m_instances)
                if (instance.Space == ControllerRumbleSpace.FOLLOW_TARGET && instance.Target == target)
                    instance.Stop();
        }

        /// <summary>現在登録されている全振動を停止し、モーターをリセットします。</summary>
        public void StopAll()
        {
            foreach (ControllerRumbleInstance instance in m_instances) instance.Stop();
            m_instances.Clear();
            m_timelineInputs.Clear();
            m_output.Reset();
        }

        // Timelineの入力は毎フレーム再提出されます。Managerが一度だけ物理出力します。
        internal void SubmitTimeline(object owner, List<ControllerRumbleTimelineSample> samples)
        {
            if (CanOutput && samples.Count > 0) m_timelineInputs[owner] = samples;
            else m_timelineInputs.Remove(owner);
        }

        internal void RemoveTimeline(object owner) => m_timelineInputs.Remove(owner);

        private void LateUpdate()
        {
            if (Instance != this) return;
            if (!CanOutput)
            {
                // ポーズ中は時間を進めず、Timelineの古い入力も保持しません。
                m_timelineInputs.Clear();
                m_output.Reset();
                return;
            }
            if (m_instances.Count == 0 && m_timelineInputs.Count == 0)
            {
                m_output.Reset();
                return;
            }

            m_mixer.Begin(m_blendMode);
            // 接続の有無とは無関係に、再生時間を進めます。
            float deltaTime = Time.unscaledDeltaTime;
            for (int i = m_instances.Count - 1; i >= 0; --i)
            {
                ControllerRumbleInstance instance = m_instances[i];
                if (instance.TryEvaluate(m_listener, out Vector2 motors))
                    m_mixer.Add(motors, instance.Priority);
                instance.Advance(deltaTime);
                if (!instance.IsPlaying) m_instances.RemoveAt(i);
            }
            foreach (List<ControllerRumbleTimelineSample> samples in m_timelineInputs.Values)
                foreach (ControllerRumbleTimelineSample sample in samples)
                    if (sample.Frame == Time.frameCount) m_mixer.Add(sample.Motors, sample.Priority);
            m_timelineInputs.Clear();

            // 固定デバイスが切断中なら他デバイスへ勝手に切り替えません。
            Gamepad gamepad = m_boundGamepad ?? Gamepad.current;
            m_output.Apply(gamepad, m_mixer.GetOutput(m_settings.MasterStrength));
        }
    }
}
