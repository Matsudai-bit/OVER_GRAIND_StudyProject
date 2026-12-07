using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>開発者ごとのPreview設定を保持します。ゲーム本編には影響しません。</summary>
    internal static class ControllerRumblePreviewSettings
    {
        private const string ENABLED_KEY = "ControllerRumbleSystem.TimelinePreview.Enabled";
        private const string STRENGTH_KEY = "ControllerRumbleSystem.TimelinePreview.Strength";
        private const string BLEND_KEY = "ControllerRumbleSystem.TimelinePreview.BlendMode";
        private const float DEFAULT_STRENGTH = 0.75f;

        // EditorPrefsの毎フレーム読み込みを避けます。
        private static bool m_enabled = EditorPrefs.GetBool(ENABLED_KEY, false);
        private static float m_strength = Mathf.Clamp01(EditorPrefs.GetFloat(STRENGTH_KEY, DEFAULT_STRENGTH));
        private static ControllerRumbleBlendMode m_blendMode = LoadBlendMode();

        internal static bool Enabled
        {
            get => m_enabled;
            set
            {
                if (m_enabled == value) return;
                m_enabled = value;
                EditorPrefs.SetBool(ENABLED_KEY, value);
                if (!value) ControllerRumblePreview.Stop();
            }
        }

        internal static float Strength
        {
            get => m_strength;
            set
            {
                value = Mathf.Clamp01(value);
                if (m_strength == value) return;
                m_strength = value;
                EditorPrefs.SetFloat(STRENGTH_KEY, value);
            }
        }

        internal static ControllerRumbleBlendMode BlendMode
        {
            get => m_blendMode;
            set
            {
                if (m_blendMode == value) return;
                m_blendMode = value;
                EditorPrefs.SetInt(BLEND_KEY, (int)value);
            }
        }

        // シーン参照・デバイスIDはEditorのセッション内だけで保持します。
        internal static Transform Listener { get; set; }
        internal static int DeviceId { get; set; }

        /// <summary>自動選択または固定選択された接続中のゲームパッドを返します。</summary>
        internal static Gamepad GetGamepad()
        {
            if (DeviceId != 0)
            {
                Gamepad selected = InputSystem.GetDeviceById(DeviceId) as Gamepad;
                return IsAvailable(selected) ? selected : null;
            }
            if (IsAvailable(Gamepad.current)) return Gamepad.current;
            foreach (Gamepad gamepad in Gamepad.all)
                if (IsAvailable(gamepad)) return gamepad;
            return null;
        }

        private static bool IsAvailable(Gamepad device) => device != null && device.added && device.enabled;

        private static ControllerRumbleBlendMode LoadBlendMode()
        {
            int mode = EditorPrefs.GetInt(BLEND_KEY, (int)ControllerRumbleBlendMode.PRIORITY);
            return System.Enum.IsDefined(typeof(ControllerRumbleBlendMode), mode)
                ? (ControllerRumbleBlendMode)mode : ControllerRumbleBlendMode.PRIORITY;
        }
    }
}
