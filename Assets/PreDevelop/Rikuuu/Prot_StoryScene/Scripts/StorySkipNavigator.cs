using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using UnityEngine.InputSystem.Utilities;

public class StorySkipNavigator : MonoBehaviour
{
    [Header("スキップ時に実行する関数")]
    [SerializeField]
    private UnityEngine.Events.UnityEvent m_onSkipAction;

    [SerializeField]
    private bool m_requireAllKeys = false;

    [Header("スキップ時に押すキー")]
    [SerializeField]
    private InputActionReference m_skipActionRef;

    [Header("スキップ関数を実行するまでの時間")]
    [SerializeField]
    private float m_skipAmount = 0.5f;

    [Header("スキップ進行度の表示")]
    // 縁取りの形を取る画像
    [SerializeField]
    private Image m_targetImage;
    // 囲む線の色
    [SerializeField]
    private Color m_outlineColor = Color.white;
    // 囲む線の太さ
    [SerializeField, Range(1, 32)]
    private int m_thickness = 4;
    // 塗りが始まる位置
    [SerializeField]
    private Image.Origin360 m_origin = Image.Origin360.Top;
    // 時計回りに塗るかどうか
    [SerializeField]
    private bool m_clockwise = true;

    [Header("ボタン押下時に表示するUI")]
    // 表示するUI
    [SerializeField]
    private GameObject m_showOnPressUI;
    // ストーリーを進めるボタン
    [SerializeField]
    private InputActionReference m_advanceActionRef;

    // UIを表示し続ける秒数
    [SerializeField]
    private float m_showDuration = 3.0f;
    // UIを表示している残り時間
    private float m_showTimer = 0.0f;

    // 全ボタンの押下を購読するためのハンドル
    private System.IDisposable m_anyButtonListener;

    // キーが同時押しされたか確認する
    private AllPressedChecker m_enterChecker;

    // ゲージ
    private float m_gauge = 0.0f;

    // 縁取りを表示する画像
    private Image m_outlineImage;
    // 縁取りのテクスチャ
    private Texture2D m_outlineTex;
    // 縁取りのスプライト
    private Sprite m_outlineSprite;
    // 縁取りを作った元のスプライト
    private Sprite m_cachedSprite;

    // スキップが確定したかどうか
    private bool m_isSkipped = false;

    private void OnEnable()
    {
        // 全ボタンの押下を購読する
        m_anyButtonListener = InputSystem.onAnyButtonPress.Call(OnAnyButtonPress);
    }

    private void OnDisable()
    {
        // 購読している場合
        if (m_anyButtonListener != null)
        {
            // 購読を解除する
            m_anyButtonListener.Dispose();
            m_anyButtonListener = null;
        }
    }

    private void Awake()
    {
        // 同時押しが必要でチェッカーが未作成の場合
        if (m_enterChecker == null && m_requireAllKeys)
        {
            // チェッカーを作る
            m_enterChecker = new AllPressedChecker(m_skipActionRef);
        }

        // キー入力を有効にする
        m_skipActionRef.action.Enable();
    }

    private void Update()
    {
        UpdateShowUI();

        // スキップが確定している場合
        if (m_isSkipped)
        {
            // 値を固定するため何もしない
            return;
        }

        bool isPressed;
        if (m_requireAllKeys)
        {
            // すべてのキーが押されたら
            isPressed = IsEnterPressed();
        }
        else
        {
            // 該当するキーが押されていたら
            isPressed = m_skipActionRef.action.IsPressed();
        }

        // ゲージが空の状態で入力が始まった場合
        if (isPressed && m_gauge <= 0.0f)
        {
            // スキップ前に最新の画像から縁取りを作り直す
            RefreshOutline();
        }

        m_gauge += isPressed ? Time.deltaTime : -Time.deltaTime;

        // 値を制限する
        m_gauge = Mathf.Clamp(m_gauge, 0.0f, m_skipAmount);

        UpdateOutlineProgress();

        // ゲージが一定量溜まったら
        if (m_gauge >= m_skipAmount)
        {
            // スキップを確定して値を固定する
            m_isSkipped = true;
            // 関数を実行する
            m_onSkipAction.Invoke();
        }
    }

    private bool IsEnterPressed()
    {
        return m_enterChecker != null && m_enterChecker.IsPressedNow(true);
    }

    // ゲージの量を縁取りの塗り量に反映する
    private void UpdateOutlineProgress()
    {
        // 縁取りが作られていない場合
        if (m_outlineImage == null)
        {
            // 何もしない
            return;
        }

        // スキップ時間が0以下の場合
        if (m_skipAmount <= 0.0f)
        {
            // 全て塗る
            m_outlineImage.fillAmount = 1.0f;
            return;
        }

        m_outlineImage.fillAmount = Mathf.Clamp01(m_gauge / m_skipAmount);
    }

    // 対象の画像の現在のスプライトから縁取りを作る
    private void RefreshOutline()
    {
        // 対象の画像が未設定の場合
        if (m_targetImage == null)
        {
            // 何もしない
            return;
        }

        Sprite sprite = m_targetImage.sprite;

        // 前回と同じスプライトの場合
        if (sprite == m_cachedSprite)
        {
            // 作り直さない
            return;
        }

        m_cachedSprite = sprite;
        DestroyOutlineAssets();

        // スプライトがない場合
        if (sprite == null)
        {
            // 縁取りを非表示にする
            SetOutlineVisible(false);
            return;
        }

        int pad = m_thickness + 1;
        m_outlineTex = CreateOutlineTexture(sprite, pad);
        m_outlineSprite = Sprite.Create(
            m_outlineTex,
            new Rect(0, 0, m_outlineTex.width, m_outlineTex.height),
            new Vector2(0.5f, 0.5f),
            100f);

        EnsureOutlineImage();

        // 余白の分だけ外側に広げる
        Rect rect = m_targetImage.rectTransform.rect;
        float scaleX = rect.width / sprite.textureRect.width;
        float scaleY = rect.height / sprite.textureRect.height;
        var rt = m_outlineImage.rectTransform;
        rt.offsetMin = new Vector2(-pad * scaleX, -pad * scaleY);
        rt.offsetMax = new Vector2(pad * scaleX, pad * scaleY);

        m_outlineImage.sprite = m_outlineSprite;
        SetOutlineVisible(true);
    }

    // 縁取りを表示する画像がなければ作る
    private void EnsureOutlineImage()
    {
        // すでに作られている場合
        if (m_outlineImage != null)
        {
            // 何もしない
            return;
        }

        var go = new GameObject("SkipOutline", typeof(RectTransform), typeof(Image));
        var rt = (RectTransform)go.transform;
        rt.SetParent(m_targetImage.rectTransform, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;

        m_outlineImage = go.GetComponent<Image>();
        m_outlineImage.color = m_outlineColor;
        m_outlineImage.raycastTarget = false;
        m_outlineImage.type = Image.Type.Filled;
        m_outlineImage.fillMethod = Image.FillMethod.Radial360;
        m_outlineImage.fillOrigin = (int)m_origin;
        m_outlineImage.fillClockwise = m_clockwise;
        m_outlineImage.fillAmount = 0.0f;
    }

    // 縁取りの表示と非表示を切り替える
    private void SetOutlineVisible(bool visible)
    {
        // 縁取りが作られている場合
        if (m_outlineImage != null)
        {
            // 表示状態を切り替える
            m_outlineImage.enabled = visible;
        }
    }

    // スプライトの外側に沿った縁取りのテクスチャを作る
    private Texture2D CreateOutlineTexture(Sprite sprite, int pad)
    {
        Rect r = sprite.textureRect;
        int w = Mathf.RoundToInt(r.width);
        int h = Mathf.RoundToInt(r.height);

        // RenderTexture経由で読み出すため、元テクスチャのRead/Write設定は不要にする
        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var prev = RenderTexture.active;

        Vector2 scale = new Vector2(r.width / sprite.texture.width, r.height / sprite.texture.height);
        Vector2 offset = new Vector2(r.x / sprite.texture.width, r.y / sprite.texture.height);
        Graphics.Blit(sprite.texture, rt, scale, offset);

        RenderTexture.active = rt;
        var src = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
        src.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        src.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);

        Color32[] srcPixels = src.GetPixels32();
        Destroy(src);

        int ow = w + pad * 2;
        int oh = h + pad * 2;
        var outPixels = new Color32[ow * oh];

        for (int y = 0; y < oh; y++)
        {
            for (int x = 0; x < ow; x++)
            {
                int sx = x - pad;
                int sy = y - pad;

                // スプライトの不透明な部分の場合
                if (IsOpaque(srcPixels, w, h, sx, sy))
                {
                    // 縁取りは描かない
                    continue;
                }

                float minDist = FindNearestOpaque(srcPixels, w, h, sx, sy, pad);
                float a = Mathf.Clamp01(m_thickness + 0.5f - minDist);

                // 縁取りの範囲外の場合
                if (a <= 0f)
                {
                    // 何もしない
                    continue;
                }

                outPixels[y * ow + x] = new Color32(255, 255, 255, (byte)(a * 255f));
            }
        }

        var tex = new Texture2D(ow, oh, TextureFormat.RGBA32, false)
        { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        tex.SetPixels32(outPixels);
        tex.Apply();
        return tex;
    }

    // 指定した座標が不透明かどうか
    private bool IsOpaque(Color32[] pixels, int w, int h, int x, int y)
    {
        // スプライトの範囲外の場合
        if (x < 0 || x >= w || y < 0 || y >= h)
        {
            // 透明として扱う
            return false;
        }

        return pixels[y * w + x].a >= 128;
    }

    // 最も近い不透明な画素までの距離を求める
    private float FindNearestOpaque(Color32[] pixels, int w, int h, int x, int y, int range)
    {
        float minDist = float.MaxValue;
        for (int dy = -range; dy <= range; dy++)
        {
            for (int dx = -range; dx <= range; dx++)
            {
                // 不透明でない場合
                if (!IsOpaque(pixels, w, h, x + dx, y + dy))
                {
                    // 次の画素へ進む
                    continue;
                }

                float d = Mathf.Sqrt(dx * dx + dy * dy);
                // これまでより近い場合
                if (d < minDist)
                {
                    // 最短距離を更新する
                    minDist = d;
                }
            }
        }
        return minDist;
    }

    // 縁取りのスプライトとテクスチャを破棄する
    private void DestroyOutlineAssets()
    {
        // 縁取りのスプライトがある場合
        if (m_outlineSprite)
        {
            // 破棄する
            Destroy(m_outlineSprite);
        }
        // 縁取りのテクスチャがある場合
        if (m_outlineTex)
        {
            // 破棄する
            Destroy(m_outlineTex);
        }
    }

    // いずれかのボタンが押されたときの処理
    private void OnAnyButtonPress(InputControl control)
    {
        // 表示するUIが未設定の場合
        if (m_showOnPressUI == null)
        {
            // 何もしない
            return;
        }

        // ストーリーを進めるボタンの場合
        if (IsAdvanceControl(control))
        {
            // 表示しない
            return;
        }

        // UIを表示する
        m_showOnPressUI.SetActive(true);
        // 表示時間を最初からにする
        m_showTimer = m_showDuration;
    }

    // 押されたボタンがストーリーを進めるボタンかどうか
    private bool IsAdvanceControl(InputControl control)
    {
        // 進めるボタンが未設定の場合
        if (m_advanceActionRef == null)
        {
            // 全てのボタンを対象にする
            return false;
        }

        var controls = m_advanceActionRef.action.controls;
        for (int i = 0; i < controls.Count; i++)
        {
            // 押されたボタンが進めるボタンと一致する場合
            if (controls[i] == control)
            {
                // 進めるボタンとして扱う
                return true;
            }
        }
        return false;
    }

    // 表示時間が過ぎたらUIを非表示にする
    private void UpdateShowUI()
    {
        // 表示中でない場合
        if (m_showTimer <= 0.0f)
        {
            // 何もしない
            return;
        }

        m_showTimer -= Time.deltaTime;

        // 表示時間が終わった場合
        if (m_showTimer <= 0.0f)
        {
            // UIを非表示にする
            m_showOnPressUI.SetActive(false);
        }
    }

    private void OnDestroy()
    {
        DestroyOutlineAssets();
    }

    /// <summary>
    /// スキップの確定を解除してゲージを空に戻す
    /// </summary>
    public void ResetSkip()
    {
        m_isSkipped = false;
        m_gauge = 0.0f;
        UpdateOutlineProgress();
    }
}