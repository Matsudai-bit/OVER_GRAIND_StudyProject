using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>InspectorテストとTimeline Previewの物理出力を一元管理します。</summary>
    [InitializeOnLoad]
    internal static class ControllerRumblePreview
    {
        // 長時間の連続出力を防ぐため、テスト全体に上限を設けます。
        internal const double MAX_TEST_SECONDS = 30.0;
        private const float MIN_PREVIEW_DURATION = 0.001f;

        // Runtimeと同じ出力クラスを使用し、実際に出力したデバイスを停止します。
        private static readonly ControllerRumbleOutput m_output = new ControllerRumbleOutput();
        private static Gamepad m_device;
        private static ControllerRumblePattern m_pattern;
        private static double m_startTime;
        private static double m_duration;
        private static float m_strength;
        // テストを開始したInspectorと、開始時に確定したループ設定。
        private static UnityEditor.Editor m_owner;
        private static bool m_loop;

        // 実際にモーターへ送ったサンプルの再生位置を保持します。
        internal static float TestProgress { get; private set; }
        internal static double TestCycleTime { get; private set; }
        internal static double TestElapsedTime { get; private set; }
        internal static double TestDuration => m_duration;
        internal static int TestCycleNumber { get; private set; }

        internal static bool CanOutput => !EditorApplication.isPlayingOrWillChangePlaymode &&
            EditorApplication.isFocused && !EditorApplication.isCompiling;
        internal static bool IsActive => m_pattern != null;
        internal static bool IsTimelinePlaying { get; private set; }
        internal static Vector2 Motors { get; private set; }
        internal static Gamepad Device => m_device;

        static ControllerRumblePreview()
        {
            AssemblyReloadEvents.beforeAssemblyReload += Stop;
            EditorApplication.quitting += Stop;
            EditorApplication.playModeStateChanged += OnPlayModeChanged;
            EditorApplication.focusChanged += OnFocusChanged;
            EditorApplication.update += Tick;
            Selection.selectionChanged += StopTest;
            InputSystem.onDeviceChange += OnDeviceChanged;
        }

        /// <summary>Inspectorのテスト振動を指定された周期とループ設定で再生します。</summary>
        /// <param name="owner">再生元のInspector。</param>
        /// <param name="pattern">振動パターン。</param>
        /// <param name="duration">1周期の長さ（秒）。</param>
        /// <param name="strength">出力倍率。</param>
        /// <param name="loop">ループするか。</param>
        internal static void Play(UnityEditor.Editor owner, ControllerRumblePattern pattern, float duration, float strength, bool loop)
        {
            // Timeline再生中はテスト振動で上書きしません。
            if (owner == null || !CanOutput || pattern == null || float.IsNaN(duration) ||
                float.IsInfinity(duration) || ControllerRumbleTimelinePreview.IsPlaying()) return;
            StopTest();
            if (ControllerRumblePreviewSettings.GetGamepad() == null) return;
            m_owner = owner;
            m_pattern = pattern;
            // 周期を圧縮せず、プリセットと同じ再生速度で評価します。
            m_duration = Mathf.Max(duration, MIN_PREVIEW_DURATION);
            m_loop = loop;
            m_strength = Mathf.Clamp01(strength);
            m_startTime = EditorApplication.timeSinceStartup;
            Tick();
        }

        /// <summary>指定Inspectorが開始したテストだけを停止します。</summary>
        internal static void Stop(UnityEditor.Editor owner)
        {
            if (ReferenceEquals(owner, m_owner)) StopTest();
        }

        /// <summary>指定Inspectorのテストが再生中か確認します。</summary>
        internal static bool IsPlayingFor(UnityEditor.Editor owner)
        {
            return IsActive && owner != null && ReferenceEquals(owner, m_owner);
        }

        /// <summary>Inspectorテストのみ停止します。Timelineには影響しません。</summary>
        internal static void StopTest()
        {
            if (m_pattern == null) return;
            ClearTest();
            if (!IsTimelinePlaying) ResetOutput();
        }

        /// <summary>全Editor振動と入力を停止します。</summary>
        internal static void Stop()
        {
            ClearTest();
            ControllerRumbleTimelinePreview.Clear();
            IsTimelinePlaying = false;
            ResetOutput();
        }

        private static void ClearTest()
        {
            // 停止後のInspectorに古い再生カーソルを残さないよう再描画します。
            UnityEditor.Editor previousOwner = m_owner;
            m_pattern = null;
            m_owner = null;
            m_loop = false;
            TestProgress = 0f;
            TestCycleTime = 0.0;
            TestElapsedTime = 0.0;
            TestCycleNumber = 0;
            if (previousOwner != null) previousOwner.Repaint();
        }

        private static void ResetOutput()
        {
            m_output.Reset();
            m_device = null;
            Motors = Vector2.zero;
        }

        /// <summary>Editorの更新時に現在の再生方式から最終出力を決定します。</summary>
        private static void Tick()
        {
            if (!CanOutput)
            {
                if (IsTimelinePlaying || IsActive || m_device != null) Stop();
                return;
            }
            if (ControllerRumbleTimelinePreview.TryGetOutput(out Vector2 timelineMotors))
            {
                ClearTest();
                IsTimelinePlaying = true;
                Apply(timelineMotors);
                return;
            }
            if (IsTimelinePlaying) ResetOutput();
            IsTimelinePlaying = false;
            if (m_pattern == null) return;

            // InspectorテストはTimelineの時刻とは独立した実時間で進行します。
            double elapsed = System.Math.Max(0.0, EditorApplication.timeSinceStartup - m_startTime);
            if (m_owner == null || elapsed >= MAX_TEST_SECONDS || (!m_loop && elapsed >= m_duration) ||
                ControllerRumblePreviewSettings.GetGamepad() == null)
            {
                StopTest();
                return;
            }

            // ループ時は周期内の時刻に戻し、同じ値を振動評価とグラフ表示に使用します。
            TestElapsedTime = elapsed;
            TestCycleTime = m_loop ? elapsed % m_duration : elapsed;
            TestCycleNumber = m_loop ? (int)System.Math.Floor(elapsed / m_duration) + 1 : 1;
            TestProgress = Mathf.Clamp01((float)(TestCycleTime / m_duration));
            Apply(m_pattern.Evaluate(TestProgress) * m_strength);

            // テスト中のみ再描画を要求します。停止時はClearTestで最後に再描画します。
            if (m_owner != null) m_owner.Repaint();
        }

        private static void Apply(Vector2 motors)
        {
            Gamepad device = ControllerRumblePreviewSettings.GetGamepad();
            m_output.Apply(device, motors);
            m_device = device;
            Motors = device == null ? Vector2.zero : motors;
        }

        private static void OnPlayModeChanged(PlayModeStateChange state) => Stop();
        private static void OnFocusChanged(bool hasFocus)
        {
            if (!hasFocus) Stop();
        }
        private static void OnDeviceChanged(InputDevice device, InputDeviceChange change)
        {
            if (device == m_device && (change == InputDeviceChange.Removed ||
                change == InputDeviceChange.Disconnected || change == InputDeviceChange.Disabled ||
                change == InputDeviceChange.SoftReset || change == InputDeviceChange.HardReset)) Stop();
        }
    }
}
