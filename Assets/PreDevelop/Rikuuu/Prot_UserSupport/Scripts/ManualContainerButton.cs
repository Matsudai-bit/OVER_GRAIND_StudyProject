using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.Video;

enum ManualElementType
{
    NONE = 0,

    IMAGE,        // 画像
    TEXT,         // テキスト
}

[Serializable]
struct ManualElement
{
    // 種類
    public ManualElementType ElementType;

    // キー画像名・文章
    public string Content;
}

public class ManualContainerButton : MonoBehaviour
{
    [Header("定数設定")]
    // 通常時文字サイズ
    [SerializeField]
    float DEFAULT_FONT_SIZE = 28;
    // 選択時文字サイズ
    [SerializeField]
    float ON_CURSOR_FONT_SIZE = 32;

    // 通常時X座標
    [SerializeField]
    float DEFAULT_POSITION_X = -30.0f;
    // 選択時
    [SerializeField]
    float ON_CURSOR_POSITION_X = 3.5f;

    [Header("ラベル設定")]
    // ラベルテキストコンポーネント
    [SerializeField]
    private TextMeshProUGUI m_label;
    // ラベルに表示する文字のフォント
    [SerializeField]
    private TMP_FontAsset m_labelFont;

    // ラベルに表示する内容
    [SerializeField]
    private string m_labelText = "null";
    // ラベルの文字色（通常）
    [SerializeField]
    private Color m_defaultLabelColor = new Color32(180, 175, 165, 255);
    // ラベルの文字色（カーソル時）
    [SerializeField]
    private Color m_onCursorLabelColor = new Color32(255, 255, 255, 255);

    [SerializeField, Header("入力画像Manager")]
    private InputCommandSpriteManager m_spriteManager;

    // 再生するビデオ
    [SerializeField]
    private VideoClip m_video;
    // ビデオプレイヤー
    [SerializeField]
    private VideoPlayer m_videoPlayer;
    [Space]

    [Header("キー説明文設定")]
    // 説明文文章
    [SerializeField]
    private ManualElement[] m_elements;
    // 説明文を生成する親オブジェクト
    [SerializeField]
    private GameObject m_parentObject;
    // キー画像Prefab
    [SerializeField]
    private Image m_image;
    // テキストPrefab
    [SerializeField]
    private TextMeshProUGUI m_text;
    [Space]

    [Header("説明文設定")]
    // 表示する文字列
    [SerializeField]
    private string m_tooltip = "null";
    // テキストコンポーネント
    [SerializeField]
    private TextMeshProUGUI m_tipText;

    public void OnCursor()
    {
        // 再生するビデオを入れ替える
        m_videoPlayer.clip = m_video;

        // 親の子を全て削除する
        ClearChildren(m_parentObject.transform);

        // 説明文を変更する
        foreach(ManualElement element in m_elements)
        {
            switch (element.ElementType)
            {
                case ManualElementType.IMAGE:
                    // オブジェクトを生成する
                    Image image = Instantiate(m_image, m_parentObject.transform, false);

                    // 画像を入れ替える
                    image.sprite = m_spriteManager.GetSprite(element.Content);
                    // 画像のサイズを整える
                    image.SetNativeSize();
                    break;

                case ManualElementType.TEXT:
                    // オブジェクトを生成する
                    TextMeshProUGUI text = Instantiate(m_text, m_parentObject.transform, false);
                    
                    // 文字列を入れ替える
                    text.text = element.Content;
                    break;

                default:
                    break;
            }

            // 文字の置き換え
            m_tipText.text = m_tooltip;
        }



        // 文字座標の設定
        Vector3 labelPosition = m_label.transform.localPosition;
        labelPosition.x = ON_CURSOR_POSITION_X;
        m_label.transform.localPosition = labelPosition;

        // 文字色の設定
        m_label.color = m_onCursorLabelColor;
        // 文字サイズの設定
        m_label.fontSize = ON_CURSOR_FONT_SIZE;
    }

    public void OnCursorExit()
    {
        // 文字座標の設定
        Vector3 labelPosition = m_label.transform.localPosition;
        labelPosition.x = DEFAULT_POSITION_X;
        m_label.transform.localPosition = labelPosition;

        // 文字色の設定
        m_label.color = m_defaultLabelColor;
        // 文字サイズの設定
        m_label.fontSize = DEFAULT_FONT_SIZE;
    }

    private void ClearChildren(Transform parent)
    {
        foreach (Transform child in parent)
        {
            // 先に非表示にして、レイアウトの計算から外す
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }
    }
}
