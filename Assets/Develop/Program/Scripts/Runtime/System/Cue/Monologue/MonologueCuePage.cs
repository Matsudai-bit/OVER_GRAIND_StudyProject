using System;
using UnityEngine;

/// <summary>
/// 独り言1ページ分の表示情報です。
/// </summary>
[Serializable]
public sealed class MonologueCuePage
{
    // Rich Text対応の表示文章
    [SerializeField, TextArea(3, 6)]
    private string m_text = string.Empty;

    // 全文表示後の待機時間（秒）
    [SerializeField, Min(0.0f)]
    private float m_displayDuration = 2.0f;

    /// <summary> 表示文章を取得します。 </summary>
    public string Text => m_text;

    /// <summary> 全文表示後の待機時間を取得します。 </summary>
    public float DisplayDuration => Mathf.Max(0.0f, m_displayDuration);
}
