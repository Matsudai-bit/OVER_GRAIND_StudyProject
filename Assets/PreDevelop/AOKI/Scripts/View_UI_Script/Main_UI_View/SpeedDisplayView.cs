using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 速度と3段階重ね塗りゲージおよびステップランプのUI表示、3D傾き演出を管理するクラスです。
/// </summary>
public class SpeedDisplayView : MonoBehaviour
{
    /// <summary>数字表示用の定数</summary>
    private const int NUMBER_SPRITE_COUNT = 10;

    /// <summary>ゲージ連番スプライトの枚数</summary>
    private const int GAUGE_SPRITE_COUNT = 150;

    /// <summary>チャージ段階の最大カウント（3で赤色MAX停止）</summary>
    private const int MAX_CHARGE_COUNT = 3;

    /// <summary>デフォルトの最高速度 (km/h)</summary>
    private const float DEFAULT_MAX_SPEED = 40f * 2.0f;

    /// <summary>通常時の数字スプライト素材 (0～9)</summary>
    [Header("通常時の数字スプライト素材 (0～9)")]
    [SerializeField] private Sprite[] m_numberSprites = new Sprite[NUMBER_SPRITE_COUNT];

    /// <summary>赤文字切り替え機能の有効化フラグ</summary>
    [Header("赤色になる速度設定")]
    [Tooltip("指定速度以上で数字を赤くする機能を有効にするか")]
    [SerializeField] private bool m_enableRedNumberThreshold = true;

    /// <summary>赤色になる速度設定</summary>
    [Tooltip("この速度(表示速度)以上になったら赤い数字になります")]
    [SerializeField] private float m_redSpeedThreshold = 40f;

    /// <summary>赤い数字スプライト素材 (0～9)</summary>
    [Header("赤い数字スプライト素材 (0～9)")]
    [SerializeField] private Sprite[] m_redNumberSprites = new Sprite[NUMBER_SPRITE_COUNT];

    /// <summary>速度の10の位表示用Image</summary>
    [Header("スピード表示用Image")]
    [SerializeField] private Image m_digit10Image;

    /// <summary>速度の1の位表示用Image</summary>
    [SerializeField] private Image m_digit1Image;

    /// <summary>速度の小数第1位表示用Image</summary>
    [SerializeField] private Image m_digitDecimalImage;

    /// <summary>ゲージ連番スプライト素材：黄色・段階0 (0～149枚)</summary>
    [Header("ゲージ連番スプライト素材 (各150枚・波アニメーション用)")]
    [SerializeField] private Sprite[] m_yellowGaugeSprites = new Sprite[GAUGE_SPRITE_COUNT];

    /// <summary>ゲージ連番スプライト素材：オレンジ・段階1 (0～149枚)</summary>
    [SerializeField] private Sprite[] m_orangeGaugeSprites = new Sprite[GAUGE_SPRITE_COUNT];

    /// <summary>ゲージ連番スプライト素材：赤色・段階2 (0～149枚)</summary>
    [SerializeField] private Sprite[] m_redGaugeSprites = new Sprite[GAUGE_SPRITE_COUNT];

    /// <summary>ゲージ表示用Image（Vgauge_barのみ指定）</summary>
    [Header("ゲージ表示用Image")]
    [SerializeField] private Image m_gaugeFillImage;

    /// <summary>ステップランプ表示用オブジェクト（Vgauge_Step内の各オブジェクト）</summary>
    [Header("チャージ段階ステップランプ表示用オブジェクト")]
    [Tooltip("黄色が最大値溜まったら点灯するオブジェクト (Vgauge_Step_Yellow)")]
    [SerializeField] private GameObject m_stepYellowObject;

    [Tooltip("オレンジが最大値溜まったら点灯するオブジェクト (Vgauge_Step_Oreng)")]
    [SerializeField] private GameObject m_stepOrangeObject;

    [Tooltip("赤色が最大値溜まったら点灯するオブジェクト (Vgauge_Step_Red)")]
    [SerializeField] private GameObject m_stepRedObject;

    /// <summary>1段階あたりのゲージ描画上限エネルギー</summary>
    [Header("チャージ段階設定")]
    [Tooltip("1段階あたりに必要なエネルギー量（デフォルト300）")]
    [SerializeField] private float m_gaugeLimitPerStage = 300f;

    /// <summary>0.0～1.0入力の長押し時に、オレンジ・赤の1段階が満タンになる秒数</summary>
    [Tooltip("割合(0～1)入力の長押し時に、オレンジ・赤の1段階が溜まる秒数")]
    [SerializeField] private float m_holdStageDuration = 1.5f;

    /// <summary>現在のチャージカウント (0:黄色チャージ中, 1:黄色MAX/オレンジ中, 2:オレンジMAX/赤中, 3:赤MAX停止)</summary>
    [Tooltip("現在のチャージ段階 (0:黄色チャージ中, 1:黄色MAX, 2:オレンジMAX, 3:赤MAX停止)")]
    [Range(0, MAX_CHARGE_COUNT)]
    [SerializeField] private int m_chargeCount = 0;

    /// <summary>波アニメーションの再生スピード (FPS)</summary>
    [Header("アニメーション設定")]
    [Tooltip("波アニメーションの再生スピード (FPS)")]
    [SerializeField] private float m_animationFps = 30f;

    /// <summary>ゲージが0%（空）の時のY座標</summary>
    [Header("ゲージ上下移動の位置設定 (Y座標)")]
    [Tooltip("ゲージが0%（空）の時のY座標（下に下がって隠れる位置）")]
    [SerializeField] private float m_minYPosition = -300f;

    /// <summary>ゲージが100%（満タン）の時のY座標</summary>
    [Tooltip("ゲージが100%（満タン）の時のY座標（通常の位置）")]
    [SerializeField] private float m_maxYPosition = 0f;

    /// <summary>ゲージ移動の滑らかさ</summary>
    [Tooltip("ゲージ移動の滑らかさ")]
    [SerializeField] private float m_moveSmoothSpeed = 15f;

    /// <summary>傾ける対象のRectTransform群</summary>
    [Header("3D Tilt Settings (エアライド風傾き)")]
    [Tooltip("傾ける対象のRectTransform群（ゲージや数字など、複数指定可能）")]
    [SerializeField] private RectTransform[] m_tiltRoots;

    /// <summary>速度0（停止時）の回転角度</summary>
    [Tooltip("速度0（停止時）の回転角度")]
    [SerializeField] private Vector3 m_zeroSpeedRotation = Vector3.zero;

    /// <summary>最高速度時の3D回転角度</summary>
    [Tooltip("最高速度時の3D回転角度 (X:上下傾き, Y:左右奥行き, Z:斜め回転)")]
    [SerializeField] private Vector3 m_maxSpeedRotation = new Vector3(10f, -25f, -12f);

    /// <summary>左右入力によるZ軸の傾き角度</summary>
    [Tooltip("左右入力（G）によるZ軸の傾き角度")]
    [SerializeField] private float m_maxTurnAngleZ = 15f;

    /// <summary>回転変化のイージングカーブ</summary>
    [Tooltip("回転変化のイージングカーブ (0:停止時 ～ 1:最高速時)")]
    [SerializeField] private AnimationCurve m_tiltCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    /// <summary>傾きの追従スピード</summary>
    [Tooltip("傾きの追従スピード")]
    [SerializeField] private float m_tiltSmoothSpeed = 8f;

    /// <summary>速度0（停止時）の位置オフセット</summary>
    [Header("Position Offset Settings (描画位置の変更)")]
    [Tooltip("速度0（停止時）の位置オフセット (X, Y, Z)")]
    [SerializeField] private Vector3 m_zeroSpeedPositionOffset = Vector3.zero;

    /// <summary>最高速度時の位置オフセット</summary>
    [Tooltip("最高速度時の位置オフセット (X:左右ずれ, Y:上下ずれ, Z:手前・奥)")]
    [SerializeField] private Vector3 m_maxSpeedPositionOffset = new Vector3(-20f, -10f, -100f);

    /// <summary>位置変化のイージングカーブ</summary>
    [Tooltip("位置変化のイージングカーブ (0:停止時 ～ 1:最高速時)")]
    [SerializeField] private AnimationCurve m_positionCurve = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);

    /// <summary>位置変化の追従スピード</summary>
    [Tooltip("位置変化の追従スピード")]
    [SerializeField] private float m_positionSmoothSpeed = 8f;

    /// <summary>現在のチャージカウントを取得します。</summary>
    public int ChargeCount => m_chargeCount;

    /// <summary>内部自動生成する重ね塗り用Image（オレンジ・中層）</summary>
    private Image m_orangeGaugeImage;

    /// <summary>内部自動生成する重ね塗り用Image（赤色・最前面）</summary>
    private Image m_redGaugeImage;

    /// <summary>現在の表示用累計エネルギー (0 ～ 900)</summary>
    private float m_currentTotalEnergy = 0f;

    /// <summary>目標の累計エネルギー (0 ～ 900)</summary>
    private float m_targetTotalEnergy = 0f;

    /// <summary>0.0～1.0入力時に溜まった最大累計エネルギー（消費時の逆算用）</summary>
    private float m_peakTotalEnergy = 0f;

    /// <summary>0.0～1.0入力での長押し継続フラグ</summary>
    private bool m_isHoldingNormalizedMax = false;

    /// <summary>前フレームの0.0～1.0入力値</summary>
    private float m_prevNormalizedInput = 0f;

    /// <summary>Inspector上でのカウント変更検知用</summary>
    private int m_lastInspectorChargeCount = 0;

    /// <summary>外部から初期化前に値が設定されたかのフラグ</summary>
    private bool m_hasExternalInput = false;

    /// <summary>各層ゲージのRectTransform</summary>
    private RectTransform m_yellowRect;
    private RectTransform m_orangeRect;
    private RectTransform m_redRect;

    /// <summary>アニメーションタイマー</summary>
    private float m_animTimer = 0f;

    /// <summary>現在のフレームインデックス</summary>
    private int m_currentFrameIndex = 0;

    /// <summary>現在の回転角度</summary>
    private Vector3 m_currentRotation;

    /// <summary>目標の回転角度</summary>
    private Vector3 m_targetRotation;

    /// <summary>現在の位置オフセット</summary>
    private Vector3 m_currentPosOffset;

    /// <summary>目標の位置オフセット</summary>
    private Vector3 m_targetPosOffset;

    /// <summary>各要素の初期位置配列</summary>
    private Vector3[] m_basePositions;

    /// <summary>
    /// 初期化処理を行います。
    /// </summary>
    private void Awake()
    {
        SetupGaugeLayers();
        AutoBindStepObjects();

        if (m_tiltRoots == null || m_tiltRoots.Length == 0)
        {
            m_tiltRoots = new RectTransform[] { GetComponent<RectTransform>() };
        }

        m_basePositions = new Vector3[m_tiltRoots.Length];
        for (int i = 0; i < m_tiltRoots.Length; i++)
        {
            if (m_tiltRoots[i] != null)
            {
                m_basePositions[i] = m_tiltRoots[i].anchoredPosition3D;
            }
        }

        m_currentRotation = m_zeroSpeedRotation;
        m_targetRotation = m_zeroSpeedRotation;
        m_currentPosOffset = m_zeroSpeedPositionOffset;
        m_targetPosOffset = m_zeroSpeedPositionOffset;

        ApplySpritesToAllLayers();

        if (!m_hasExternalInput)
        {
            ResetCharge();
        }
        else
        {
            UpdateAllGaugeLayerPositions();
            UpdateStepIndicators();
        }
    }

    /// <summary>
    /// ステップランプオブジェクトがInspectorで未設定の場合、名前から自動検索して紐付けます。
    /// </summary>
    private void AutoBindStepObjects()
    {
        if (m_stepYellowObject == null)
        {
            Transform t = FindDeepChild(transform, "Vgauge_Step_Yellow");
            if (t != null) m_stepYellowObject = t.gameObject;
        }
        if (m_stepOrangeObject == null)
        {
            Transform t = FindDeepChild(transform, "Vgauge_Step_Oreng") ?? FindDeepChild(transform, "Vgauge_Step_Orange");
            if (t != null) m_stepOrangeObject = t.gameObject;
        }
        if (m_stepRedObject == null)
        {
            Transform t = FindDeepChild(transform, "Vgauge_Step_Red");
            if (t != null) m_stepRedObject = t.gameObject;
        }
    }

    /// <summary>
    /// 階層下から指定名のTransformを再帰検索します。
    /// </summary>
    private Transform FindDeepChild(Transform parent, string childName)
    {
        foreach (Transform child in parent)
        {
            if (child.name == childName) return child;
            Transform result = FindDeepChild(child, childName);
            if (result != null) return result;
        }
        return null;
    }

    /// <summary>
    /// Vgauge_bar（黄色・最背面）の上に、オレンジ（中層）・赤（最前面）の重ね描画レイヤーを生成します。
    /// </summary>
    private void SetupGaugeLayers()
    {
        if (m_gaugeFillImage == null) return;

        m_yellowRect = m_gaugeFillImage.rectTransform;
        int baseSiblingIndex = m_yellowRect.GetSiblingIndex();

        m_orangeGaugeImage = CreateOverlayGaugeImage(m_gaugeFillImage, "OrangeGaugeLayer", baseSiblingIndex + 1);
        m_orangeRect = m_orangeGaugeImage.rectTransform;

        m_redGaugeImage = CreateOverlayGaugeImage(m_gaugeFillImage, "RedGaugeLayer", baseSiblingIndex + 2);
        m_redRect = m_redGaugeImage.rectTransform;
    }

    /// <summary>
    /// ベースとなるVgauge_barから重ね描画用レイヤーを作成します。
    /// </summary>
    private Image CreateOverlayGaugeImage(Image baseImage, string layerName, int siblingIndex)
    {
        GameObject obj = Instantiate(baseImage.gameObject, baseImage.transform.parent);
        obj.name = layerName;

        for (int i = obj.transform.childCount - 1; i >= 0; i--)
        {
            Destroy(obj.transform.GetChild(i).gameObject);
        }

        obj.transform.SetSiblingIndex(siblingIndex);
        return obj.GetComponent<Image>();
    }

    /// <summary>
    /// 毎フレームのUI更新処理を行います。
    /// </summary>
    private void Update()
    {
        if (m_lastInspectorChargeCount != m_chargeCount)
        {
            SetChargeCount(m_chargeCount);
        }

        UpdateNormalizedHoldCharge();
        AnimateGaugeSprites();
        UpdateGaugeEnergySmooth();
    }

    /// <summary>
    /// 傾き演出と3層ゲージ位置・ステップランプの同期を確定させます。
    /// </summary>
    private void LateUpdate()
    {
        UpdateTransformEffects();
        UpdateAllGaugeLayerPositions();
        UpdateStepIndicators();
    }

    /// <summary>
    /// 各色が最大値（満タン）まで溜まったかどうかでステップランプの点灯/消灯を切り替えます。
    /// ・黄色ランプ：黄色が最大値（300以上）溜まったら点灯
    /// ・オレンジランプ：オレンジが最大値（600以上）溜まったら点灯
    /// ・赤色ランプ：赤色が最大値（900以上）溜まったら点灯
    /// </summary>
    private void UpdateStepIndicators()
    {
        if (m_gaugeLimitPerStage <= 0f) return;

        const float epsilon = 0.01f;

        if (m_stepYellowObject != null)
        {
            bool showYellow = m_currentTotalEnergy >= (m_gaugeLimitPerStage - epsilon);
            if (m_stepYellowObject.activeSelf != showYellow) m_stepYellowObject.SetActive(showYellow);
        }

        if (m_stepOrangeObject != null)
        {
            bool showOrange = m_currentTotalEnergy >= (m_gaugeLimitPerStage * 2f - epsilon);
            if (m_stepOrangeObject.activeSelf != showOrange) m_stepOrangeObject.SetActive(showOrange);
        }

        if (m_stepRedObject != null)
        {
            bool showRed = m_currentTotalEnergy >= (m_gaugeLimitPerStage * MAX_CHARGE_COUNT - epsilon);
            if (m_stepRedObject.activeSelf != showRed) m_stepRedObject.SetActive(showRed);
        }
    }

    /// <summary>
    /// 0.0～1.0入力の長押し維持中に、オレンジ→赤→カウント3停止までエネルギーを積み上げます。
    /// </summary>
    private void UpdateNormalizedHoldCharge()
    {
        if (!m_isHoldingNormalizedMax || m_gaugeLimitPerStage <= 0f) return;

        float maxEnergy = m_gaugeLimitPerStage * MAX_CHARGE_COUNT;
        float duration = Mathf.Max(0.1f, m_holdStageDuration);
        float addSpeed = m_gaugeLimitPerStage / duration;

        m_targetTotalEnergy = Mathf.Min(m_targetTotalEnergy + addSpeed * Time.deltaTime, maxEnergy);
        m_peakTotalEnergy = Mathf.Max(m_peakTotalEnergy, m_targetTotalEnergy);
    }

    /// <summary>
    /// 3層すべての連番スプライトを同期してループ再生します。
    /// </summary>
    private void AnimateGaugeSprites()
    {
        m_animTimer += Time.deltaTime;
        if (m_animTimer >= (1f / m_animationFps))
        {
            m_animTimer = 0f;
            m_currentFrameIndex = (m_currentFrameIndex + 1) % GAUGE_SPRITE_COUNT;
            ApplySpritesToAllLayers();
        }
    }

    /// <summary>
    /// 現在のフレームインデックスのスプライトを3層それぞれに適用します。
    /// </summary>
    private void ApplySpritesToAllLayers()
    {
        ApplySpriteToImage(m_gaugeFillImage, m_yellowGaugeSprites);
        ApplySpriteToImage(m_orangeGaugeImage, m_orangeGaugeSprites);
        ApplySpriteToImage(m_redGaugeImage, m_redGaugeSprites);
    }

    /// <summary>
    /// 指定Imageに現在のフレームのスプライトを設定します。
    /// </summary>
    private void ApplySpriteToImage(Image targetImage, Sprite[] sprites)
    {
        if (targetImage == null || sprites == null || sprites.Length == 0) return;

        int index = m_currentFrameIndex % sprites.Length;
        if (sprites[index] != null)
        {
            targetImage.sprite = sprites[index];
        }
    }

    /// <summary>
    /// 累計エネルギーを目標値へ追従させ、現在のカウント (0～3) を更新します。
    /// </summary>
    private void UpdateGaugeEnergySmooth()
    {
        if (m_gaugeLimitPerStage <= 0f) return;

        float maxEnergy = m_gaugeLimitPerStage * MAX_CHARGE_COUNT;
        float energySpeed = m_moveSmoothSpeed * m_gaugeLimitPerStage;

        m_currentTotalEnergy = Mathf.MoveTowards(
            m_currentTotalEnergy,
            Mathf.Clamp(m_targetTotalEnergy, 0f, maxEnergy),
            energySpeed * Time.deltaTime
        );

        const float epsilon = 0.01f;
        int newCount = Mathf.FloorToInt((m_currentTotalEnergy + epsilon) / m_gaugeLimitPerStage);
        m_chargeCount = Mathf.Clamp(newCount, 0, MAX_CHARGE_COUNT);
        m_lastInspectorChargeCount = m_chargeCount;
    }

    /// <summary>
    /// 現在の累計エネルギーから黄色・オレンジ・赤それぞれの高さ(Y座標)を計算して重ね描画します。
    /// </summary>
    private void UpdateAllGaugeLayerPositions()
    {
        if (m_gaugeLimitPerStage <= 0f) return;

        float yellowRatio = Mathf.Clamp01(m_currentTotalEnergy / m_gaugeLimitPerStage);
        float orangeRatio = Mathf.Clamp01((m_currentTotalEnergy - m_gaugeLimitPerStage) / m_gaugeLimitPerStage);
        float redRatio = Mathf.Clamp01((m_currentTotalEnergy - (m_gaugeLimitPerStage * 2f)) / m_gaugeLimitPerStage);

        if (m_yellowRect != null)
        {
            int baseIdx = m_yellowRect.GetSiblingIndex();
            if (m_orangeRect != null) m_orangeRect.SetSiblingIndex(baseIdx + 1);
            if (m_redRect != null) m_redRect.SetSiblingIndex(baseIdx + 2);
        }

        UpdateSingleLayerPosition(m_gaugeFillImage, m_yellowRect, yellowRatio);
        UpdateSingleLayerPosition(m_orangeGaugeImage, m_orangeRect, orangeRatio);
        UpdateSingleLayerPosition(m_redGaugeImage, m_redRect, redRatio);
    }

    /// <summary>
    /// 1層分のゲージのY座標・傾き同期・表示ON/OFFを更新します。
    /// </summary>
    private void UpdateSingleLayerPosition(Image image, RectTransform rect, float ratio)
    {
        if (image == null || rect == null) return;

        bool isVisible = ratio > 0.001f;
        if (image.enabled != isVisible)
        {
            image.enabled = isVisible;
        }

        Vector3 pos = rect.anchoredPosition3D;
        if (m_yellowRect != null && rect != m_yellowRect)
        {
            pos.x = m_yellowRect.anchoredPosition3D.x;
            pos.z = m_yellowRect.anchoredPosition3D.z;
            rect.localRotation = m_yellowRect.localRotation;
            rect.localScale = m_yellowRect.localScale;
        }

        pos.y = Mathf.Lerp(m_minYPosition, m_maxYPosition, ratio);
        rect.anchoredPosition3D = pos;
    }

    /// <summary>
    /// 登録された全RectTransformの回転・描画位置を一括更新します。
    /// </summary>
    private void UpdateTransformEffects()
    {
        if (m_tiltRoots == null) return;

        m_currentRotation = Vector3.Lerp(
            m_currentRotation, m_targetRotation, Time.deltaTime * m_tiltSmoothSpeed
        );
        m_currentPosOffset = Vector3.Lerp(
            m_currentPosOffset, m_targetPosOffset, Time.deltaTime * m_positionSmoothSpeed
        );

        Quaternion targetQuaternion = Quaternion.Euler(m_currentRotation);

        for (int i = 0; i < m_tiltRoots.Length; i++)
        {
            RectTransform root = m_tiltRoots[i];
            if (root != null)
            {
                root.localRotation = targetQuaternion;
                root.anchoredPosition3D = m_basePositions[i] + m_currentPosOffset;
            }
        }
    }

    /// <summary>
    /// 速度表示と3D傾き・描画位置演出を更新します。
    /// </summary>
    public void UpdateSpeed(float speed, float maxSpeed = DEFAULT_MAX_SPEED, float turnInput = 0f)
    {
        speed *= 3.5f;
        if (speed >= 99.9f) speed = 99.9f;

        Sprite[] activeSprites = (m_enableRedNumberThreshold && speed >= m_redSpeedThreshold) ? m_redNumberSprites : m_numberSprites;

        if (activeSprites != null && activeSprites.Length >= NUMBER_SPRITE_COUNT)
        {
            int speedInt = Mathf.FloorToInt(speed);
            int digit10 = (speedInt / 10) % 10;
            int digit1 = speedInt % 10;
            int digitDecimal = Mathf.FloorToInt((speed - speedInt) * 10f) % 10;

            if (m_digit10Image != null)
            {
                m_digit10Image.enabled = true;
                m_digit10Image.sprite = activeSprites[digit10];
            }
            if (m_digit1Image != null) m_digit1Image.sprite = activeSprites[digit1];
            if (m_digitDecimalImage != null) m_digitDecimalImage.sprite = activeSprites[digitDecimal];
        }

        float rawRatio = Mathf.Clamp01(speed / maxSpeed);
        float tiltRatio = (m_tiltCurve != null) ? m_tiltCurve.Evaluate(rawRatio) : rawRatio;
        float posRatio = (m_positionCurve != null) ? m_positionCurve.Evaluate(rawRatio) : rawRatio;

        Vector3 rot = Vector3.Lerp(m_zeroSpeedRotation, m_maxSpeedRotation, tiltRatio);
        rot.z += Mathf.Clamp(turnInput, -1f, 1f) * m_maxTurnAngleZ;
        m_targetRotation = rot;
        m_targetPosOffset = Vector3.Lerp(m_zeroSpeedPositionOffset, m_maxSpeedPositionOffset, posRatio);
    }

    /// <summary>
    /// 累計エネルギー量（0～900以上）からチャージ段階と3層重ね塗りゲージを更新します。
    /// </summary>
    public void UpdateChargeEnergy(float totalEnergy)
    {
        if (m_gaugeLimitPerStage <= 0f) return;

        m_hasExternalInput = true;
        m_isHoldingNormalizedMax = false;

        float maxEnergy = m_gaugeLimitPerStage * MAX_CHARGE_COUNT;
        m_targetTotalEnergy = Mathf.Clamp(totalEnergy, 0f, maxEnergy);
        m_peakTotalEnergy = m_targetTotalEnergy;

        const float epsilon = 0.01f;
        int newCount = Mathf.FloorToInt((m_targetTotalEnergy + epsilon) / m_gaugeLimitPerStage);
        m_chargeCount = Mathf.Clamp(newCount, 0, MAX_CHARGE_COUNT);
        m_lastInspectorChargeCount = m_chargeCount;
        UpdateStepIndicators();
    }

    /// <summary>
    /// ゲージ値で更新します（0.0～1.0の割合、または1.0超の累計エネルギー値の両方に対応）。
    /// </summary>
    public void UpdateGauge(float gaugeValue)
    {
        if (m_gaugeLimitPerStage <= 0f) return;

        m_hasExternalInput = true;
        float clamped = Mathf.Max(0f, gaugeValue);

        if (clamped > 1.001f)
        {
            UpdateChargeEnergy(clamped);
            return;
        }

        if (clamped <= 0.0001f)
        {
            m_isHoldingNormalizedMax = false;
            m_prevNormalizedInput = 0f;
            m_peakTotalEnergy = 0f;
            m_targetTotalEnergy = 0f;
            return;
        }

        if (clamped >= 0.999f)
        {
            if (!m_isHoldingNormalizedMax)
            {
                m_isHoldingNormalizedMax = true;
                if (m_targetTotalEnergy < m_gaugeLimitPerStage)
                {
                    m_targetTotalEnergy = m_gaugeLimitPerStage;
                }
                m_peakTotalEnergy = Mathf.Max(m_peakTotalEnergy, m_targetTotalEnergy);
            }
            m_prevNormalizedInput = 1f;
            return;
        }

        m_isHoldingNormalizedMax = false;

        if (clamped < m_prevNormalizedInput && m_peakTotalEnergy > m_gaugeLimitPerStage)
        {
            m_targetTotalEnergy = m_peakTotalEnergy * clamped;
        }
        else
        {
            if (m_peakTotalEnergy <= m_gaugeLimitPerStage)
            {
                m_targetTotalEnergy = clamped * m_gaugeLimitPerStage;
                m_peakTotalEnergy = Mathf.Max(m_peakTotalEnergy, m_targetTotalEnergy);
            }
            else
            {
                m_targetTotalEnergy = Mathf.Max(m_targetTotalEnergy, m_peakTotalEnergy * clamped);
            }
        }

        m_prevNormalizedInput = clamped;
    }

    /// <summary>
    /// チャージ段階のカウントを直接指定します (0:初期, 1:黄色MAX, 2:オレンジMAX, 3:赤MAX停止)。
    /// </summary>
    public void SetChargeCount(int count)
    {
        int clampedCount = Mathf.Clamp(count, 0, MAX_CHARGE_COUNT);
        m_chargeCount = clampedCount;
        m_lastInspectorChargeCount = clampedCount;

        m_isHoldingNormalizedMax = false;
        m_targetTotalEnergy = clampedCount * m_gaugeLimitPerStage;
        m_currentTotalEnergy = m_targetTotalEnergy;
        m_peakTotalEnergy = m_targetTotalEnergy;
        UpdateAllGaugeLayerPositions();
        UpdateStepIndicators();
    }

    /// <summary>
    /// チャージとゲージ表示を完全に0（空・カウント0）へリセットします。
    /// </summary>
    public void ResetCharge()
    {
        m_prevNormalizedInput = 0f;
        SetChargeCount(0);
    }
}