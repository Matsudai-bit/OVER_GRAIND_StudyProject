using UnityEngine;

namespace ControllerRumbleSystem
{
    /// <summary>振動のユーザー設定をキャッシュし、PlayerPrefsへ保存します。</summary>
    public sealed class ControllerRumbleSettings
    {
        // 旧VibrationSettingsとキーを分け、移行は明示的に行います。
        private const string ENABLED_KEY = "ControllerRumble.Enabled";
        private const string STRENGTH_KEY = "ControllerRumble.MasterStrength";
        private bool m_isEnabled;
        private float m_masterStrength;

        internal ControllerRumbleSettings()
        {
            m_isEnabled = PlayerPrefs.GetInt(ENABLED_KEY, 1) != 0;
            m_masterStrength = Mathf.Clamp01(PlayerPrefs.GetFloat(STRENGTH_KEY, 1f));
        }

        /// <summary>振動の有効状態を取得します。</summary>
        public bool IsEnabled => m_isEnabled;
        /// <summary>全体の強度倍率を取得します。</summary>
        public float MasterStrength => m_masterStrength;

        internal void SetEnabled(bool isEnabled)
        {
            if (m_isEnabled == isEnabled) return;
            m_isEnabled = isEnabled;
            PlayerPrefs.SetInt(ENABLED_KEY, isEnabled ? 1 : 0);
        }

        internal void SetMasterStrength(float strength)
        {
            m_masterStrength = Mathf.Clamp01(strength);
            PlayerPrefs.SetFloat(STRENGTH_KEY, m_masterStrength);
        }

        internal void Save() => PlayerPrefs.Save();
    }
}
