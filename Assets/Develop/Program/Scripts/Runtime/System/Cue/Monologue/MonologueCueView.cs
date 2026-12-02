using TMPro;
using UnityEngine;

/// <summary>
/// 独り言の背景と文章の表示を担当します。
/// </summary>
[DisallowMultipleComponent]
public sealed class MonologueCueView : MonoBehaviour
{
    // 背景と文章をまとめてフェードするグループ
    [SerializeField, Header("UI参照")]
    private CanvasGroup m_canvasGroup;

    // 文字送り対象のTextMeshPro
    [SerializeField]
    private TMP_Text m_text;

    /// <summary> 必要なUI参照が有効か取得します。 </summary>
    public bool IsReady => m_canvasGroup != null && m_text != null &&
        m_canvasGroup.gameObject.activeInHierarchy && m_text.isActiveAndEnabled;

    /// <summary> 現在の透過率を取得します。 </summary>
    public float Alpha => m_canvasGroup != null ? m_canvasGroup.alpha : 0.0f;

    private void Awake()
    {
        ResetView();
    }

    /// <summary>
    /// UIを非表示にして初期状態へ戻します。
    /// </summary>
    public void ResetView()
    {
        SetAlpha(0.0f);
        ClearText();

        // ゲームプレイ中の入力を遮らない
        if (m_canvasGroup != null)
        {
            m_canvasGroup.interactable = false;
            m_canvasGroup.blocksRaycasts = false;
        }
    }

    /// <summary>
    /// 背景と文章の透過率を設定します。
    /// </summary>
    /// <param name="alpha">0から1の透過率。</param>
    public void SetAlpha(float alpha)
    {
        if (m_canvasGroup != null)
        {
            m_canvasGroup.alpha = Mathf.Clamp01(alpha);
        }
    }

    /// <summary>
    /// 文章を消去します。背景の透過率は変更しません。
    /// </summary>
    public void ClearText()
    {
        if (m_text == null)
        {
            return;
        }

        m_text.maxVisibleCharacters = 0;
        m_text.text = string.Empty;
    }

    /// <summary>
    /// 文章全体を解析して文字送りの準備をします。
    /// </summary>
    /// <param name="text">Rich Text対応の文章。</param>
    /// <param name="characterCount">TMPが解析した文字数。</param>
    /// <param name="error">表示できない理由。</param>
    /// <returns>true：準備成功。false：表示不可。</returns>
    public bool TryPrepareText(string text, out int characterCount, out string error)
    {
        characterCount = 0;
        error = string.Empty;

        if (!IsReady)
        {
            error = "独り言UIが有効ではありません。";
            return false;
        }

        // 全文を解析してレイアウトを確定する（描画フレームを挟まない）
        m_text.richText = true;
        m_text.parseCtrlCharacters = false;
        m_text.maxVisibleCharacters = int.MaxValue;
        m_text.text = text;
        m_text.ForceMeshUpdate();

        // 自動折り返しによって上限行数を超えた場合も表示しない
        if (m_text.textInfo.lineCount > MonologueCueTextValidator.MAX_LINES || m_text.isTextOverflowing)
        {
            ClearText();
            error = "文章がUIの表示領域に収まりません。RectTransformやフォントサイズを確認してください。";
            return false;
        }

        characterCount = m_text.textInfo.characterCount;
        m_text.maxVisibleCharacters = 0;
        m_text.ForceMeshUpdate();
        return true;
    }

    /// <summary>
    /// 表示する文字数を設定します。
    /// </summary>
    /// <param name="count">表示文字数。</param>
    public void SetVisibleCharacterCount(int count)
    {
        if (m_text != null)
        {
            m_text.maxVisibleCharacters = Mathf.Max(0, count);
        }
    }
}
