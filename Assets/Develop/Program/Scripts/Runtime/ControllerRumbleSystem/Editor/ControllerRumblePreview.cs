using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>InspectorテストとTimeline Previewの物理出力を一元管理します。</summary>
    [InitializeOnLoad]
    internal static class ControllerRumblePreview
    {
        private const float MAX_PREVIEW_DURATION = 5f;
        private const float MIN_PREVIEW_DURATION = 0.001f;

        // Runtimeと同じ出力クラスを使用し、実際に出力したデバイスを停止します。
        private static readonly ControllerRumbleOutput m_output = new ControllerRumbleOutput();
        private static Gamepad m_device;
        private static ControllerRumblePattern m_pattern;
        private static double m_startTime;
        private static double m_duration;
        private static float m_strength;
        private static object m_owner;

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

        /// <summary>Inspectorから1周期のテスト振動を再生します。</summary>
        internal static void Play(object owner, ControllerRumblePattern pattern, float duration, float strength)
        {
            // Timeline再生中はテスト振動で上書きしません。
            if (!CanOutput || pattern == null || ControllerRumbleTimelinePreview.IsPlaying()) return;
            StopTest();
            if (ControllerRumblePreviewSettings.GetGamepad() == null) return;
            m_owner = owner;
            m_pattern = pattern;
            m_duration = Mathf.Clamp(duration, MIN_PREVIEW_DURATION, MAX_PREVIEW_DURATION);
            m_strength = Mathf.Clamp01(strength);
            m_startTime = EditorApplication.timeSinceStartup;
            Tick();
        }

        internal static void Stop(object owner)
        {
            if (ReferenceEquals(owner, m_owner)) StopTest();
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
            m_pattern = null;
            m_owner = null;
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
            double elapsed = EditorApplication.timeSinceStartup - m_startTime;
            if (elapsed >= m_duration || ControllerRumblePreviewSettings.GetGamepad() == null)
            {
                StopTest();
                return;
            }
            Apply(m_pattern.Evaluate((float)(elapsed / m_duration)) * m_strength);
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
