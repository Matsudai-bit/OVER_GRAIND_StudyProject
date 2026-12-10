using UnityEngine;
using UnityEngine.UI;

public class ReadyButtonAnimation : MonoBehaviour
{
    // 明滅させるボタン本体の画像
    [SerializeField]
    Image m_image;

    [Header("Frame")]
    // フレームのみの画像
    [SerializeField]
    Image m_frameImage;

    [Header("Color")]
    // 暗いときの色
    [SerializeField]
    Color m_dimColor = new Color(0.6f, 0.6f, 0.6f, 1f);
    // 明るいときの色
    [SerializeField]
    Color m_brightColor = Color.white;

    [Header("Glow (HDR) - ボタン本体")]
    // ボタン本体に重ねる発光色
    [SerializeField, ColorUsage(false, true)]
    Color m_glowColor = new Color(3f, 2f, 0.5f, 1f);
    // ボタン本体の発光レイヤーの最大alpha
    [SerializeField, Range(0f, 1f)]
    float m_glowMaxAlpha = 0.5f;

    [Header("Glow (HDR) - フレーム")]
    // フレームに重ねる発光色
    [SerializeField, ColorUsage(false, true)]
    Color m_frameGlowColor = new Color(8f, 5f, 1f, 1f);
    // フレームの発光レイヤーの最大alpha
    [SerializeField, Range(0f, 1f)]
    float m_frameGlowMaxAlpha = 1.0f;

    [Header("Ripple (フレームの波紋)")]
    // 波紋の発光色
    [SerializeField, ColorUsage(false, true)]
    Color m_rippleColor = new Color(3f, 2f, 0.5f, 1f);
    // 波紋の最大alpha
    [SerializeField, Range(0f, 1f)]
    float m_rippleMaxAlpha = 0.5f;
    // 点滅の明るさがこの値を超えた瞬間に波紋を発生させる
    [SerializeField, Range(0.01f, 1f)]
    float m_rippleTriggerLevel = 0.5f;
    // 波紋の本数
    [SerializeField, Range(1, 4)]
    int m_rippleCount = 2;
    // 波紋が広がる距離
    [SerializeField]
    float m_rippleExpand = 14f;
    // 波紋が消えるまでの長さ
    [SerializeField, Range(0.05f, 1f)]
    float m_rippleDuration = 0.4f;
    // 2本目以降の発生遅延
    [SerializeField, Range(0f, 0.5f)]
    float m_rippleStagger = 0.08f;

    [Header("Press (ボタンを押したとき)")]
    // 点滅から光り続ける状態へ移るまでの秒数
    [SerializeField]
    float m_pressFadeTime = 0.15f;
    // 押したときだけ重ねる発光色
    [SerializeField, ColorUsage(false, true)]
    Color m_pressGlowColor = new Color(6f, 4f, 1f, 1f);
    // 押したときの発光レイヤーの最大alpha
    [SerializeField, Range(0f, 1f)]
    float m_pressGlowMaxAlpha = 0.6f;
    // 押したときのフレーム発光色
    [SerializeField, ColorUsage(false, true)]
    Color m_pressFrameGlowColor = new Color(16f, 10f, 2f, 1f);
    // 押したときのフレーム発光レイヤーの最大alpha
    [SerializeField, Range(0f, 1f)]
    float m_pressFrameGlowMaxAlpha = 1.0f;
    // 押したときの波紋の最大alpha
    [SerializeField, Range(0f, 1f)]
    float m_pressRippleMaxAlpha = 1.0f;
    // 押したときの波紋が広がる距離
    [SerializeField]
    float m_pressRippleExpand = 28f;

    [Header("Timing")]
    // 1回の明滅にかかる秒数
    [SerializeField]
    float m_period = 1.7f;
    // 再生開始時の位置
    [SerializeField, Range(0f, 1f)]
    float m_startPhase = 0.3f;
    // 一時停止中も動き続けるかどうか
    [SerializeField]
    bool m_useUnscaledTime = true;

    [Header("Curve (横: 1周期 0〜1 / 縦: 0=暗い 1=明るい)")]
    [SerializeField]
    AnimationCurve m_curve = new AnimationCurve(
        new Keyframe(0.00f, 0f),
        new Keyframe(0.30f, 1f),
        new Keyframe(0.55f, 1f),
        new Keyframe(0.85f, 0f),
        new Keyframe(1.00f, 0f));

    // 停止時に戻す色
    Color m_idleColor;
    // 再生中かどうか
    bool m_playing;
    // 押されて光り続ける状態かどうか
    bool m_pressed;
    // 押された瞬間の明るさ
    float m_pressStartK;
    // 光り続ける状態への移行具合
    float m_pressBlend;
    // 現在の周期内の位置
    float m_phase;
    // 現在の点滅の明るさ
    float m_currentK;

    // ボタン本体の発光用
    RawImage m_glow;
    Texture2D m_glowTex;

    // フレームの発光用
    RawImage m_frameGlow;
    Texture2D m_frameGlowTex;

    // 押したとき専用の発光用
    RawImage m_pressGlow;
    Texture2D m_pressGlowTex;
    RawImage m_pressFrameGlow;
    Texture2D m_pressFrameGlowTex;

    // フレームの波紋用
    RawImage[] m_ripples;
    Texture2D m_rippleTex;
    // 各波紋の発生からの経過
    float[] m_rippleElapsed;
    // 1フレーム前の点滅の明るさ
    float m_prevK;
    // 今回の波紋が押したとき用の強い波紋かどうか
    bool m_rippleStrong;

    void Awake()
    {
        m_idleColor = m_image.color;

        BuildGlow();
        BuildFrameGlow();
        BuildRipples();
        BuildPressGlow();

        // 再生するまでフレームを非表示にする
        SetFrameVisible(false);
    }

    // ボタン本体の発光レイヤーを作る
    void BuildGlow()
    {
        m_glowTex = CreateSolidHdrTexture(m_glowColor);

        m_glow = CreateOverlay("Glow", m_image.rectTransform);
        m_glow.texture = m_glowTex;
    }

    // フレームの発光レイヤーを作る
    void BuildFrameGlow()
    {
        // フレーム画像がない場合
        if (m_frameImage == null || m_frameImage.sprite == null)
        {
            // 何もしない
            return;
        }

        m_frameGlowTex = CreateHdrSpriteTexture(m_frameImage.sprite, m_frameGlowColor);

        m_frameGlow = CreateOverlay("FrameGlow", m_frameImage.rectTransform);
        m_frameGlow.texture = m_frameGlowTex;
    }

    // フレームの波紋レイヤーを作る
    void BuildRipples()
    {
        // フレーム画像がない場合
        if (m_frameImage == null || m_frameImage.sprite == null)
        {
            // 何もしない
            return;
        }

        m_rippleTex = CreateHdrSpriteTexture(m_frameImage.sprite, m_rippleColor);

        m_ripples = new RawImage[m_rippleCount];
        m_rippleElapsed = new float[m_rippleCount];
        for (int i = 0; i < m_rippleCount; i++)
        {
            var ripple = CreateOverlay($"FrameRipple_{i}", m_frameImage.rectTransform);
            ripple.texture = m_rippleTex;
            m_ripples[i] = ripple;
            // 発生していない状態にする
            m_rippleElapsed[i] = 999f;
        }
    }

    // 押したとき専用の発光レイヤーを作る
    void BuildPressGlow()
    {
        m_pressGlowTex = CreateSolidHdrTexture(m_pressGlowColor);
        m_pressGlow = CreateOverlay("PressGlow", m_image.rectTransform);
        m_pressGlow.texture = m_pressGlowTex;

        // フレーム画像がない場合
        if (m_frameImage == null || m_frameImage.sprite == null)
        {
            // 何もしない
            return;
        }

        m_pressFrameGlowTex = CreateHdrSpriteTexture(m_frameImage.sprite, m_pressFrameGlowColor);
        m_pressFrameGlow = CreateOverlay("PressFrameGlow", m_frameImage.rectTransform);
        m_pressFrameGlow.texture = m_pressFrameGlowTex;
    }

    // 親と同じ大きさで重ねるRawImageを作る
    RawImage CreateOverlay(string name, RectTransform parent)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(RawImage));
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;

        var img = go.GetComponent<RawImage>();
        img.raycastTarget = false;
        img.color = new Color(1f, 1f, 1f, 0f);
        return img;
    }

    // RawImage.colorは0〜1に収まるため、HDR値をテクスチャに焼き込む
    Color ToTexColor(Color c)
    {
        // Linearカラースペースの場合
        if (QualitySettings.activeColorSpace == ColorSpace.Linear)
        {
            // Linearに変換する
            c = c.linear;
        }
        c.a = 1f;
        return c;
    }

    // 単色のHDRテクスチャを作る
    Texture2D CreateSolidHdrTexture(Color hdr)
    {
        var tex = new Texture2D(1, 1, TextureFormat.RGBAHalf, false, true)
        { wrapMode = TextureWrapMode.Clamp };
        tex.SetPixel(0, 0, ToTexColor(hdr));
        tex.Apply();
        return tex;
    }

    // スプライトのalphaを引き継いだHDRテクスチャを作る
    Texture2D CreateHdrSpriteTexture(Sprite sprite, Color hdr)
    {
        Rect r = sprite.textureRect;
        int w = Mathf.RoundToInt(r.width);
        int h = Mathf.RoundToInt(r.height);

        var rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Linear);
        var prev = RenderTexture.active;

        // スプライト部分だけをRenderTextureにコピーする
        Vector2 scale = new Vector2(r.width / sprite.texture.width, r.height / sprite.texture.height);
        Vector2 offset = new Vector2(r.x / sprite.texture.width, r.y / sprite.texture.height);
        Graphics.Blit(sprite.texture, rt, scale, offset);

        RenderTexture.active = rt;
        var src = new Texture2D(w, h, TextureFormat.RGBA32, false, true);
        src.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        src.Apply();
        RenderTexture.active = prev;
        RenderTexture.ReleaseTemporary(rt);

        // alphaだけを使い、色はHDR値で塗りつぶす
        Color baseColor = ToTexColor(hdr);
        Color[] pixels = src.GetPixels();
        for (int i = 0; i < pixels.Length; i++)
        {
            pixels[i] = new Color(baseColor.r, baseColor.g, baseColor.b, pixels[i].a);
        }
        Destroy(src);

        var tex = new Texture2D(w, h, TextureFormat.RGBAHalf, false, true)
        { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    /// <summary>明滅を開始する</summary>
    public void Play()
    {
        m_playing = true;
        m_pressed = false;
        m_phase = m_startPhase;
        // 開始直後から明るければ波紋を出す
        m_prevK = 0f;

        SetFrameVisible(true);
    }

    /// <summary>ボタンを押したときに強い波紋と拡大を再生する</summary>
    public void Press()
    {
        // 連打されている場合
        if (m_pressed)
        {
            // 何もしない
            return;
        }

        m_pressed = true;
        m_playing = true;
        m_pressStartK = m_currentK;
        m_pressBlend = 0f;

        SetFrameVisible(true);
        // 強い波紋を発生させる
        TriggerRipples(true);
    }

    /// <summary>明滅を止めて元の色に戻す</summary>
    public void Stop()
    {
        m_playing = false;
        m_pressed = false;
        m_currentK = 0f;
        m_image.color = m_idleColor;
        SetGlowAlpha(m_glow, 0f);
        SetGlowAlpha(m_frameGlow, 0f);
        SetGlowAlpha(m_pressGlow, 0f);
        SetGlowAlpha(m_pressFrameGlow, 0f);
        HideRipples();

        SetFrameVisible(false);
    }

    void Update()
    {
        // 再生中でない場合
        if (!m_playing)
        {
            // 何もしない
            return;
        }

        float dt = m_useUnscaledTime ? Time.unscaledDeltaTime : Time.deltaTime;

        float k;
        // 押されている場合
        if (m_pressed)
        {
            // 押された瞬間の明るさから光り続ける状態へ移る
            m_pressBlend = (m_pressFadeTime <= 0f)
                ? 1f
                : Mathf.MoveTowards(m_pressBlend, 1f, dt / m_pressFadeTime);
            k = Mathf.Lerp(m_pressStartK, 1f, m_pressBlend);
        }
        else
        {
            // 点滅を進める
            m_phase = Mathf.Repeat(m_phase + dt / m_period, 1f);
            k = m_curve.Evaluate(m_phase);
        }
        m_currentK = k;

        m_image.color = Color.Lerp(m_dimColor, m_brightColor, k);
        SetGlowAlpha(m_glow, k * m_glowMaxAlpha);
        SetGlowAlpha(m_frameGlow, k * m_frameGlowMaxAlpha);

        // 押したときだけ強い発光を重ねる
        float press = m_pressed ? m_pressBlend : 0f;
        SetGlowAlpha(m_pressGlow, press * m_pressGlowMaxAlpha);
        SetGlowAlpha(m_pressFrameGlow, press * m_pressFrameGlowMaxAlpha);

        UpdateRipples(k, dt, !m_pressed);
    }

    // 全ての波紋を発生させる
    void TriggerRipples(bool strong = false)
    {
        // 波紋が作られていない場合
        if (m_rippleElapsed == null)
        {
            // 何もしない
            return;
        }

        m_rippleStrong = strong;
        for (int i = 0; i < m_rippleElapsed.Length; i++)
        {
            // 2本目以降は発生を遅らせる
            m_rippleElapsed[i] = -i * m_rippleStagger;
        }
    }

    // 波紋を外側へ広げながらフェードアウトさせる
    void UpdateRipples(float k, float dt, bool autoTrigger)
    {
        // 波紋が作られていない場合
        if (m_ripples == null)
        {
            // 何もしない
            return;
        }

        // 自動発生が有効で点滅が明るくなった瞬間の場合
        if (autoTrigger && m_prevK < m_rippleTriggerLevel && k >= m_rippleTriggerLevel)
        {
            // 通常の波紋を発生させる
            TriggerRipples();
        }
        m_prevK = k;

        float maxExpand = m_rippleStrong ? m_pressRippleExpand : m_rippleExpand;
        float maxAlpha = m_rippleStrong ? m_pressRippleMaxAlpha : m_rippleMaxAlpha;

        float step = dt / m_period;
        for (int i = 0; i < m_ripples.Length; i++)
        {
            m_rippleElapsed[i] += step;

            float elapsed = m_rippleElapsed[i];
            float p = elapsed / m_rippleDuration;

            var ripple = m_ripples[i];
            // 発生待ちまたは消え切っている場合
            if (elapsed < 0f || p >= 1f)
            {
                // 非表示にして次の波紋へ進む
                ripple.color = new Color(1f, 1f, 1f, 0f);
                continue;
            }

            // 最初は速く、だんだんゆっくり広げる
            float ease = 1f - (1f - p) * (1f - p);
            float expand = maxExpand * ease;

            var rt = ripple.rectTransform;
            rt.offsetMin = new Vector2(-expand, -expand);
            rt.offsetMax = new Vector2(expand, expand);

            // 発生直後に素早く現して、その後フェードアウトさせる
            float fadeIn = Mathf.Clamp01(p * 8f);
            float fadeOut = (1f - p) * (1f - p);
            ripple.color = new Color(1f, 1f, 1f, maxAlpha * fadeIn * fadeOut);
        }
    }

    // 全ての波紋を非表示にする
    void HideRipples()
    {
        // 波紋が作られていない場合
        if (m_ripples == null)
        {
            // 何もしない
            return;
        }

        for (int i = 0; i < m_ripples.Length; i++)
        {
            m_ripples[i].color = new Color(1f, 1f, 1f, 0f);
            m_rippleElapsed[i] = 999f;
        }
    }

    // 発光レイヤーのalphaを設定する
    void SetGlowAlpha(RawImage glow, float a)
    {
        // 発光レイヤーがない場合
        if (glow == null)
        {
            // 何もしない
            return;
        }
        glow.color = new Color(1f, 1f, 1f, a);
    }

    // フレーム画像の表示と非表示を切り替える
    void SetFrameVisible(bool visible)
    {
        // フレーム画像がある場合
        if (m_frameImage != null)
        {
            // 表示状態を切り替える
            m_frameImage.enabled = visible;
        }
    }

    void OnDisable()
    {
        // 再生中の場合
        if (m_playing)
        {
            // 停止する
            Stop();
        }
    }

    void OnDestroy()
    {
        // ボタン本体の発光テクスチャがある場合
        if (m_glowTex)
        {
            // 破棄する
            Destroy(m_glowTex);
        }
        // フレームの発光テクスチャがある場合
        if (m_frameGlowTex)
        {
            // 破棄する
            Destroy(m_frameGlowTex);
        }
        // 波紋のテクスチャがある場合
        if (m_rippleTex)
        {
            // 破棄する
            Destroy(m_rippleTex);
        }
        // 押したときの発光テクスチャがある場合
        if (m_pressGlowTex)
        {
            // 破棄する
            Destroy(m_pressGlowTex);
        }
        // 押したときのフレーム発光テクスチャがある場合
        if (m_pressFrameGlowTex)
        {
            // 破棄する
            Destroy(m_pressFrameGlowTex);
        }
    }
}