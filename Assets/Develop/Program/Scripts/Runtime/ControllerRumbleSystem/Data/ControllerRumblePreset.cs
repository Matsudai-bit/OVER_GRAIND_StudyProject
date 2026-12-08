using UnityEngine;

namespace ControllerRumbleSystem
{
    /// <summary>
    /// 再利用可能な振動プリセットです。再生状態は保持しません。
    /// </summary>
    [CreateAssetMenu(fileName = "NewControllerRumblePreset", menuName = "Controller Rumble/Preset")]
    public sealed class ControllerRumblePreset : ScriptableObject
    {
        // 最小の周期時間（秒）です。Editorアセンブリからも参照できるようpublicに定義します。
        public const float MIN_DURATION = 0.001f;

        [Header("再生設定")]
        // 1周期の長さ（秒）です。
        [SerializeField, Min(MIN_DURATION)] private float m_duration = 0.2f;
        // ループ再生するかどうかです。
        [SerializeField] private bool m_loop = false;

        [Header("振動パターン")]
        // 左右モーターと距離減衰の設定パターンです。
        [SerializeField] private ControllerRumblePattern m_pattern = new ControllerRumblePattern();

        /// <summary>1周期の長さ（秒）を取得します。</summary>
        public float Duration => Mathf.Max(MIN_DURATION, m_duration);

        /// <summary>ループ再生の既定値を取得します。</summary>
        public bool Loop => m_loop;

        /// <summary>振動パターンを取得します。</summary>
        public ControllerRumblePattern Pattern => m_pattern;
    }
}