using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace ControllerRumbleSystem
{
    /// <summary>Timeline上で振動プリセットまたは個別パターンを指定します。</summary>
    public sealed class ControllerRumbleClip : PlayableAsset, ITimelineClipAsset
    {
        [Header("プリセット（未指定なら個別設定）")]
        [SerializeField] private ControllerRumblePreset m_preset;
        [Header("個別設定（プリセット未指定時）")]
        [SerializeField, Min(ControllerRumblePreset.MIN_DURATION)] private float m_duration = 0.2f;
        [SerializeField] private ControllerRumblePattern m_pattern = new ControllerRumblePattern();
        [Header("再生時の上書き")]
        [SerializeField, Range(0f, 1f)] private float m_strengthMultiplier = 1f;
        [SerializeField] private bool m_useDistanceAttenuation = false;
        [SerializeField] private ExposedReference<Transform> m_followTarget;

        /// <summary>初期配置時のクリップ長を取得します。</summary>
        public override double duration => m_preset != null ? m_preset.Duration : Mathf.Max(ControllerRumblePreset.MIN_DURATION, m_duration);
        /// <summary>クリップのブレンドを許可します。速度変更・Clip In・外挿は使用しません。</summary>
        public ClipCaps clipCaps => ClipCaps.Blending;
        /// <summary>現在選択されている振動パターンを取得します。</summary>
        public ControllerRumblePattern Pattern => m_preset != null ? m_preset.Pattern : m_pattern;
        /// <summary>クリップ固有の強度倍率を取得します。</summary>
        public float StrengthMultiplier => m_strengthMultiplier;

        /// <summary>Timelineグラフへ振動用Playableを生成します。</summary>
        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            ScriptPlayable<ControllerRumbleBehaviour> playable = ScriptPlayable<ControllerRumbleBehaviour>.Create(graph);
            playable.GetBehaviour().Initialize(Pattern, m_strengthMultiplier, m_useDistanceAttenuation,
                m_followTarget.Resolve(graph.GetResolver()));
            return playable;
        }
    }
}
