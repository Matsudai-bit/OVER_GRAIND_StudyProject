using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace ControllerRumbleSystem
{
    /// <summary>
    /// Timeline上で振動プリセットまたは個別パターンを指定するクリップアセットです。
    /// </summary>
    public sealed class ControllerRumbleClip : PlayableAsset, ITimelineClipAsset
    {
        [Header("プリセット（未指定なら個別設定）")]
        // 参照する振動プリセットアセットです。
        [SerializeField] private ControllerRumblePreset m_preset;

        [Header("個別設定（プリセット未指定時）")]
        // 1周期の基準となる長さ（秒）です。
        [SerializeField, Min(ControllerRumblePreset.MIN_DURATION)] private float m_duration = 0.2f;
        // Timeline上で配置したクリップ長に基準周期とフレーム数を自動調整するかどうかです。
        [SerializeField] private bool m_autoSyncDurationWithClip = true;
        // クリップ固有の振動パターン設定です。
        [SerializeField] private ControllerRumblePattern m_pattern = new ControllerRumblePattern();

        [Header("Timeline再生時の挙動・上書き")]
        // クリップ長に対する波形の伸縮・反復モードです。
        [SerializeField] private ControllerRumbleClipTimeMode m_timeMode = ControllerRumbleClipTimeMode.STRETCH_TO_CLIP;
        // クリップ単位の出力強度倍率です。
        [SerializeField, Range(0f, 1f)] private float m_strengthMultiplier = 1f;
        // 3D距離減衰を使用するかどうかです。
        [SerializeField] private bool m_useDistanceAttenuation = false;
        // 3D距離減衰時の振動発生源Transform参照です。
        [SerializeField] private ExposedReference<Transform> m_followTarget;

        /// <summary>初期配置時のクリップ長（秒）を取得します。</summary>
        public override double duration => CycleDuration;

        /// <summary>クリップのブレンドを許可します。速度変更・Clip In・外挿は使用しません。</summary>
        public ClipCaps clipCaps => ClipCaps.Blending;

        /// <summary>現在選択されている振動パターンを取得します。</summary>
        public ControllerRumblePattern Pattern => m_preset != null ? m_preset.Pattern : m_pattern;

        /// <summary>1周期の基準時間（秒）を取得します。</summary>
        public float CycleDuration => m_preset != null
            ? m_preset.Duration
            : Mathf.Max(ControllerRumblePreset.MIN_DURATION, m_duration);

        /// <summary>Timeline上のクリップ長に基準周期を自動調整するかどうかを取得します。</summary>
        public bool AutoSyncDurationWithClip => m_autoSyncDurationWithClip;

        /// <summary>Timelineクリップ長に対する時間モードを取得します。</summary>
        public ControllerRumbleClipTimeMode TimeMode => m_timeMode;

        /// <summary>クリップ固有の強度倍率を取得します。</summary>
        public float StrengthMultiplier => m_strengthMultiplier;

        /// <summary>
        /// Timelineグラフへ振動評価用のPlayableを生成します。
        /// </summary>
        /// <param name="graph">所属するPlayableGraph。</param>
        /// <param name="owner">PlayableDirectorがアタッチされたGameObject。</param>
        /// <returns>初期化済みのScriptPlayable。</returns>
        public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
        {
            ScriptPlayable<ControllerRumbleBehaviour> playable = ScriptPlayable<ControllerRumbleBehaviour>.Create(graph);
            bool syncWithClip = m_preset == null && m_autoSyncDurationWithClip;
            playable.GetBehaviour().Initialize(
                Pattern,
                m_strengthMultiplier,
                m_useDistanceAttenuation,
                m_followTarget.Resolve(graph.GetResolver()),
                m_timeMode,
                CycleDuration,
                syncWithClip);
            return playable;
        }
    }
}