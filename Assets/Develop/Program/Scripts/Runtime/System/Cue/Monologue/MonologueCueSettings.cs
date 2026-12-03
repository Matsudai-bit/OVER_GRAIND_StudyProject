using UnityEngine;

/// <summary>
/// 独り言Cueに共通する演出設定です。
/// </summary>
[CreateAssetMenu(fileName = "MonologueCueSettings", menuName = "Game/Gameplay/Cue/Monologue Settings")]
public sealed class MonologueCueSettings : ScriptableObject
{
    private const float MIN_CHARACTERS_PER_SECOND = 1.0f;

    // 出現前の待機時間（秒）
    [SerializeField, Header("表示開始"), Min(0.0f)]
    [Tooltip("Cue開始から背景のフェードインを始めるまでの時間です。")]
    private float m_appearanceDelay = 0.0f;

    // フェードイン時間（秒）
    [SerializeField, Header("フェード演出"), Min(0.0f)]
    private float m_fadeInDuration = 0.25f;

    // フェードアウト時間（秒）
    [SerializeField, Min(0.0f)]
    private float m_fadeOutDuration = 0.25f;

    // 1秒間に表示する文字数
    [SerializeField, Header("文字送り"), Min(MIN_CHARACTERS_PER_SECOND)]
    [Tooltip("文字装飾タグを除いたTextMeshProの文字単位で表示します。")]
    private float m_charactersPerSecond = 30.0f;

    // ポーズ中にも演出を進めるか
    [SerializeField, Header("時間制御")]
    [Tooltip("有効にするとTime.timeScaleの影響を受けません。")]
    private bool m_useUnscaledTime = false;

    /// <summary> 出現前の待機時間を取得します。 </summary>
    public float AppearanceDelay => Mathf.Max(0.0f, m_appearanceDelay);
    /// <summary> フェードイン時間を取得します。 </summary>
    public float FadeInDuration => Mathf.Max(0.0f, m_fadeInDuration);
    /// <summary> フェードアウト時間を取得します。 </summary>
    public float FadeOutDuration => Mathf.Max(0.0f, m_fadeOutDuration);
    /// <summary> 1秒間に表示する文字数を取得します。 </summary>
    public float CharactersPerSecond => Mathf.Max(MIN_CHARACTERS_PER_SECOND, m_charactersPerSecond);
    /// <summary> 非スケール時間を使用するか取得します。 </summary>
    public bool UseUnscaledTime => m_useUnscaledTime;
}
