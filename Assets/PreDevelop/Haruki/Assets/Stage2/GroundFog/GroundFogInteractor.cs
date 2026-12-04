using UnityEngine;

/// <summary>
/// 霧に対するインタラクションの動作モード。
/// </summary>
public enum GroundFogInteractorMode
{
    STIR_ONLY,
    OBSTACLE_ONLY,
    STIR_AND_OBSTACLE
}

/// <summary>
/// 霧のシミュレーション上で扱うコリジョン形状。
/// </summary>
public enum GroundFogShapeType
{
    CIRCLE,
    BOX
}

/// <summary>
/// 地面の霧に対して「かき分け」「遮蔽」「ジャンプ離陸・着地衝撃」を与えるコンポーネントです。
/// プレイヤー、敵、柱、壁などにアタッチして使用します。
/// </summary>
public class GroundFogInteractor : MonoBehaviour
{
    // 速度算出時の最小デルタタイム
    private const float MIN_DELTA_TIME = 0.0001f;

    // 手動設定時の最小サイズ
    private const float MIN_EXTENT_SIZE = 0.05f;

    // 霧への浸かり具合が最大（1.0）とみなされる浸水高さ割合
    private const float FULL_SUBMERSION_RATIO = 0.4f;

    // 遮蔽物として有効になる最小浸かり具合
    private const float MIN_OBSTACLE_SUBMERSION = 0.2f;

    // ジャンプ判定時の霧上面からの許容マージン（メートル）
    private const float JUMP_HEIGHT_MARGIN = 0.8f;

    // 離陸・着地イベントの誤爆防止クールダウン（秒）
    private const float JUMP_EVENT_COOLDOWN = 0.2f;

    /// <summary>
    /// 霧に対する反応モード。
    /// </summary>
    [Header("基本設定")]
    [SerializeField]
    private GroundFogInteractorMode m_interactorMode = GroundFogInteractorMode.STIR_AND_OBSTACLE;

    /// <summary>
    /// 参照するコライダーから形状とサイズを自動取得するかどうか。
    /// </summary>
    [SerializeField]
    private bool m_useColliderBounds = true;

    /// <summary>
    /// 自動取得時に使用するコライダー（未設定時は自身のコライダーを検索）。
    /// </summary>
    [SerializeField]
    private Collider m_targetCollider;

    /// <summary>
    /// 手動設定時の形状タイプ。
    /// </summary>
    [SerializeField]
    private GroundFogShapeType m_shapeType = GroundFogShapeType.CIRCLE;

    /// <summary>
    /// 手動設定時の半径（円形用）。
    /// </summary>
    [SerializeField]
    private float m_radius = 0.6f;

    /// <summary>
    /// 手動設定時の半サイズ X/Z（矩形用）。
    /// </summary>
    [SerializeField]
    private Vector2 m_boxHalfExtents = new Vector2(0.5f, 0.5f);

    /// <summary>
    /// 手動設定時の高さ範囲（ローカル基準の下端・上端）。
    /// </summary>
    [SerializeField]
    private Vector2 m_manualHeightRange = new Vector2(-1.0f, 1.0f);

    /// <summary>
    /// コライダーのサイズに加える余白。
    /// </summary>
    [SerializeField]
    private float m_extentPadding = 0.1f;

    /// <summary>
    /// 移動時に霧を進行方向へ引きずる強さの倍率。
    /// </summary>
    [Header("勢いに応じたかき分け設定")]
    [SerializeField]
    [Range(0.0f, 5.0f)]
    private float m_stirStrength = 1.4f;

    /// <summary>
    /// 移動時に霧を左右へ押し広げる（船首波）強さの倍率。
    /// </summary>
    [SerializeField]
    [Range(0.0f, 5.0f)]
    private float m_pushOutStrength = 1.1f;

    /// <summary>
    /// 歩行レベルの基準速度（m/s）。これ以下では穏やかに霧を揺らします。
    /// </summary>
    [SerializeField]
    [Range(0.1f, 10.0f)]
    private float m_walkReferenceSpeed = 2.0f;

    /// <summary>
    /// ダッシュレベルの基準速度（m/s）。これ以上で最大のかき分け・航跡表現になります。
    /// </summary>
    [SerializeField]
    [Range(1.0f, 25.0f)]
    private float m_sprintReferenceSpeed = 7.5f;

    /// <summary>
    /// ジャンプの離陸・着地による一時的な吹き飛ばしを有効にするかどうか。
    /// </summary>
    [Header("ジャンプ離陸・着地リアクション")]
    [SerializeField]
    private bool m_enableJumpReaction = true;

    /// <summary>
    /// 離陸とみなす上向き速度の閾値（m/s）。
    /// </summary>
    [SerializeField]
    [Range(0.5f, 15.0f)]
    private float m_takeoffVelocityThreshold = 2.8f;

    /// <summary>
    /// 離陸時の押し広げ半径（メートル）。
    /// </summary>
    [SerializeField]
    [Range(0.5f, 10.0f)]
    private float m_takeoffBlastRadius = 2.4f;

    /// <summary>
    /// 離陸時の押し広げ強度（m/s）。
    /// </summary>
    [SerializeField]
    [Range(1.0f, 25.0f)]
    private float m_takeoffBlastStrength = 7.5f;

    /// <summary>
    /// 離陸時の中心密度クリア割合（0〜1）。
    /// </summary>
    [SerializeField]
    [Range(0.0f, 1.0f)]
    private float m_takeoffDensityClear = 0.45f;

    /// <summary>
    /// 着地とみなす落下速度の最小閾値（m/s）。
    /// </summary>
    [SerializeField]
    [Range(0.5f, 15.0f)]
    private float m_landingFallSpeedThreshold = 2.2f;

    /// <summary>
    /// 着地衝撃が最大強度に達する落下速度の基準値（m/s）。
    /// </summary>
    [SerializeField]
    [Range(2.0f, 30.0f)]
    private float m_maxLandingReferenceSpeed = 11.0f;

    /// <summary>
    /// 着地時の基準押し広げ半径（メートル）。落下勢いに応じて増減します。
    /// </summary>
    [SerializeField]
    [Range(0.5f, 15.0f)]
    private float m_landingBlastRadius = 3.8f;

    /// <summary>
    /// 着地時の基準押し広げ強度（m/s）。落下勢いに応じて増減します。
    /// </summary>
    [SerializeField]
    [Range(1.0f, 35.0f)]
    private float m_landingBlastStrength = 13.0f;

    /// <summary>
    /// 着地時の中心密度クリア割合（0〜1）。
    /// </summary>
    [SerializeField]
    [Range(0.0f, 1.0f)]
    private float m_landingDensityClear = 0.75f;

    // 運動追跡用キャッシュ
    private Vector3 m_previousPosition;
    private Vector2 m_frameStartPositionXZ;
    private Vector2 m_currentVelocityXZ;
    private float m_previousVelocityY;
    private float m_currentSpeedFactor;
    private bool m_isInitialized;

    // ジャンプ・落下状態追跡用
    private bool m_wasNearFog;
    private bool m_isFalling;
    private float m_peakFallSpeed;
    private float m_takeoffCooldownTimer;
    private float m_landingCooldownTimer;

    /// <summary>
    /// 現在のインタラクションモードを取得します。
    /// </summary>
    public GroundFogInteractorMode InteractorMode => m_interactorMode;

    /// <summary>
    /// かき分けの引きずり強さを取得します。
    /// </summary>
    public float StirStrength => m_stirStrength;

    /// <summary>
    /// 左右へ押し広げる強さを取得します。
    /// </summary>
    public float PushOutStrength => m_pushOutStrength;

    /// <summary>
    /// 現在のXZ平面上の移動速度を取得します。
    /// </summary>
    public Vector2 CurrentVelocityXZ => m_currentVelocityXZ;

    /// <summary>
    /// 今フレーム移動前のXZ座標を取得します（高速移動の軌跡補間用）。
    /// </summary>
    public Vector2 PreviousPositionXZ => m_frameStartPositionXZ;

    /// <summary>
    /// 正規化された現在の移動勢い係数（0〜1.5）を取得します。
    /// </summary>
    public float CurrentSpeedFactor => m_currentSpeedFactor;

    private void Awake()
    {
        if (m_useColliderBounds && m_targetCollider == null)
        {
            m_targetCollider = GetComponent<Collider>();
        }
    }

    private void OnEnable()
    {
        Vector3 pos = transform.position;
        m_previousPosition = pos;
        m_frameStartPositionXZ = new Vector2(pos.x, pos.z);
        m_currentVelocityXZ = Vector2.zero;
        m_previousVelocityY = 0.0f;
        m_currentSpeedFactor = 0.0f;
        m_wasNearFog = false;
        m_isFalling = false;
        m_peakFallSpeed = 0.0f;
        m_takeoffCooldownTimer = 0.0f;
        m_landingCooldownTimer = 0.0f;
        m_isInitialized = true;

        GroundFogController.RegisterInteractor(this);
    }

    private void OnDisable()
    {
        GroundFogController.UnregisterInteractor(this);
        m_isInitialized = false;
    }

    /// <summary>
    /// 移動速度・勢い係数・ジャンプ離陸および着地判定を更新します。
    /// </summary>
    /// <param name="deltaTime">経過時間（秒）。</param>
    /// <param name="fogMinY">霧領域の下端Y座標。</param>
    /// <param name="fogMaxY">霧領域の上端Y座標。</param>
    /// <param name="controller">衝撃波の発火先コントローラー。</param>
    public void UpdateMotion(float deltaTime, float fogMinY, float fogMaxY, GroundFogController controller)
    {
        Vector3 currentPosition = transform.position;

        // クールダウンタイマーを更新
        if (m_takeoffCooldownTimer > 0.0f)
        {
            m_takeoffCooldownTimer = Mathf.Max(0.0f, m_takeoffCooldownTimer - deltaTime);
        }

        if (m_landingCooldownTimer > 0.0f)
        {
            m_landingCooldownTimer = Mathf.Max(0.0f, m_landingCooldownTimer - deltaTime);
        }

        if (!m_isInitialized || deltaTime < MIN_DELTA_TIME)
        {
            m_previousPosition = currentPosition;
            m_frameStartPositionXZ = new Vector2(currentPosition.x, currentPosition.z);
            m_currentVelocityXZ = Vector2.zero;
            m_previousVelocityY = 0.0f;
            m_currentSpeedFactor = 0.0f;
            m_isInitialized = true;
            return;
        }

        // 遮蔽専用モードは速度計算・ジャンプ判定を省略
        if (m_interactorMode == GroundFogInteractorMode.OBSTACLE_ONLY)
        {
            m_frameStartPositionXZ = new Vector2(currentPosition.x, currentPosition.z);
            m_currentVelocityXZ = Vector2.zero;
            m_currentSpeedFactor = 0.0f;
            m_previousPosition = currentPosition;
            return;
        }

        // 前フレーム位置を軌跡始点として保持
        m_frameStartPositionXZ = new Vector2(m_previousPosition.x, m_previousPosition.z);

        // 水平・垂直速度を算出
        Vector3 displacement = currentPosition - m_previousPosition;
        m_currentVelocityXZ = new Vector2(displacement.x / deltaTime, displacement.z / deltaTime);
        float currentVelocityY = displacement.y / deltaTime;

        // 水平移動の勢い係数を算出（歩行〜ダッシュ〜超高速を滑らかにマッピング）
        float horizontalSpeed = m_currentVelocityXZ.magnitude;
        float speedSpan = Mathf.Max(m_sprintReferenceSpeed - m_walkReferenceSpeed, 0.1f);
        if (horizontalSpeed <= m_walkReferenceSpeed)
        {
            m_currentSpeedFactor = Mathf.Clamp01(horizontalSpeed / Mathf.Max(m_walkReferenceSpeed, 0.1f)) * 0.25f;
        }
        else
        {
            float sprintRatio = (horizontalSpeed - m_walkReferenceSpeed) / speedSpan;
            m_currentSpeedFactor = Mathf.Clamp(0.25f + sprintRatio * 0.75f, 0.25f, 1.5f);
        }

        // ジャンプ離陸・着地の自動判定
        if (m_enableJumpReaction && controller != null)
        {
            EvaluateJumpAndLanding(currentPosition, currentVelocityY, fogMinY, fogMaxY, controller);
        }

        m_previousVelocityY = currentVelocityY;
        m_previousPosition = currentPosition;
    }

    /// <summary>
    /// 外部のキャラクター制御スクリプトから明示的にジャンプ離陸を通知します。
    /// </summary>
    /// <param name="upwardSpeed">離陸時の上向き初速度（m/s）。</param>
    public void NotifyJumpTakeoff(float upwardSpeed)
    {
        GroundFogController controller = GroundFogController.ActiveInstance;
        if (controller == null || m_takeoffCooldownTimer > 0.0f)
        {
            return;
        }

        TriggerTakeoffBlast(transform.position, upwardSpeed, controller);
    }

    /// <summary>
    /// 外部のキャラクター制御スクリプトから明示的に着地を通知します。
    /// </summary>
    /// <param name="impactSpeed">着地時の落下速度（正の値、m/s）。</param>
    public void NotifyLanding(float impactSpeed)
    {
        GroundFogController controller = GroundFogController.ActiveInstance;
        if (controller == null || m_landingCooldownTimer > 0.0f)
        {
            return;
        }

        TriggerLandingBlast(transform.position, Mathf.Abs(impactSpeed), controller);
    }

    /// <summary>
    /// シミュレーションに渡す形状・位置・回転・高さ範囲を取得します。
    /// </summary>
    /// <param name="centerXZ">ワールド空間のXZ中心座標。</param>
    /// <param name="halfExtents">形状サイズ（円形はXに半径、矩形はX/Zの半サイズ）。</param>
    /// <param name="rightAxisXZ">矩形のローカル右方向（XZ正規化ベクトル）。</param>
    /// <param name="shapeType">算出された形状タイプ。</param>
    /// <param name="minY">ワールド空間の下端Y座標。</param>
    /// <param name="maxY">ワールド空間の上端Y座標。</param>
    public void GetSimulationShape(
        out Vector2 centerXZ,
        out Vector2 halfExtents,
        out Vector2 rightAxisXZ,
        out GroundFogShapeType shapeType,
        out float minY,
        out float maxY)
    {
        Vector3 right3D = transform.right;
        rightAxisXZ = new Vector2(right3D.x, right3D.z);
        if (rightAxisXZ.sqrMagnitude < MIN_DELTA_TIME)
        {
            rightAxisXZ = Vector2.right;
        }
        else
        {
            rightAxisXZ.Normalize();
        }

        if (m_useColliderBounds && m_targetCollider != null)
        {
            GetShapeFromCollider(out centerXZ, out halfExtents, out shapeType, out minY, out maxY);
            return;
        }

        Vector3 worldPos = transform.position;
        centerXZ = new Vector2(worldPos.x, worldPos.z);
        shapeType = m_shapeType;

        if (m_shapeType == GroundFogShapeType.CIRCLE)
        {
            float finalRadius = Mathf.Max(m_radius + m_extentPadding, MIN_EXTENT_SIZE);
            halfExtents = new Vector2(finalRadius, finalRadius);
        }
        else
        {
            float halfX = Mathf.Max(m_boxHalfExtents.x + m_extentPadding, MIN_EXTENT_SIZE);
            float halfZ = Mathf.Max(m_boxHalfExtents.y + m_extentPadding, MIN_EXTENT_SIZE);
            halfExtents = new Vector2(halfX, halfZ);
        }

        minY = worldPos.y + m_manualHeightRange.x;
        maxY = worldPos.y + m_manualHeightRange.y;
    }

    /// <summary>
    /// 霧の高さ範囲に対してオブジェクトがどの程度浸かっているか（0〜1）を算出します。
    /// </summary>
    /// <param name="objectMinY">オブジェクトの下端Y座標。</param>
    /// <param name="objectMaxY">オブジェクトの上端Y座標。</param>
    /// <param name="fogMinY">霧領域の下端Y座標。</param>
    /// <param name="fogMaxY">霧領域の上端Y座標。</param>
    /// <returns>霧への浸かり具合（0：非接触、1：十分に浸かっている）。</returns>
    public float CalculateSubmersion(float objectMinY, float objectMaxY, float fogMinY, float fogMaxY)
    {
        float overlap = Mathf.Min(objectMaxY, fogMaxY) - Mathf.Max(objectMinY, fogMinY);
        if (overlap <= 0.0f)
        {
            return 0.0f;
        }

        float fogHeight = Mathf.Max(fogMaxY - fogMinY, 0.1f);
        float objectHeight = Mathf.Max(objectMaxY - objectMinY, 0.1f);
        float referenceHeight = Mathf.Min(fogHeight * FULL_SUBMERSION_RATIO, objectHeight);

        return Mathf.Clamp01(overlap / Mathf.Max(referenceHeight, 0.05f));
    }

    /// <summary>
    /// 現在の設定でかき分けを行うかどうかを返します。
    /// </summary>
    /// <returns>
    /// true：移動によるかき分けを行います。
    /// false：かき分けを行いません。
    /// </returns>
    public bool CanStirFog()
    {
        return m_interactorMode == GroundFogInteractorMode.STIR_ONLY
            || m_interactorMode == GroundFogInteractorMode.STIR_AND_OBSTACLE;
    }

    /// <summary>
    /// 現在の設定と浸かり具合で遮蔽物として機能するかどうかを返します。
    /// </summary>
    /// <param name="submersion">霧への浸かり具合（0〜1）。</param>
    /// <returns>
    /// true：霧を遮蔽します。
    /// false：霧を遮蔽しません。
    /// </returns>
    public bool CanBlockFog(float submersion)
    {
        bool modeAllows = m_interactorMode == GroundFogInteractorMode.OBSTACLE_ONLY
            || m_interactorMode == GroundFogInteractorMode.STIR_AND_OBSTACLE;

        return modeAllows && submersion >= MIN_OBSTACLE_SUBMERSION;
    }

    /// <summary>
    /// 垂直速度と霧との位置関係から離陸・着地を自動検知します。
    /// </summary>
    private void EvaluateJumpAndLanding(
        Vector3 currentPosition,
        float currentVelocityY,
        float fogMinY,
        float fogMaxY,
        GroundFogController controller)
    {
        GetVerticalBounds(out float minY, out float maxY);
        bool isNearFogNow = minY <= (fogMaxY + JUMP_HEIGHT_MARGIN) && maxY >= (fogMinY - 0.5f);

        // 1. 離陸の検知（霧の近くで下向き・静止状態から急上昇した瞬間）
        bool isTakeoffImpulse = m_previousVelocityY < (m_takeoffVelocityThreshold * 0.45f)
            && currentVelocityY >= m_takeoffVelocityThreshold;

        if (isTakeoffImpulse && (isNearFogNow || m_wasNearFog) && m_takeoffCooldownTimer <= 0.0f)
        {
            TriggerTakeoffBlast(currentPosition, currentVelocityY, controller);
            m_isFalling = false;
            m_peakFallSpeed = 0.0f;
        }

        // 2. 落下速度の追跡
        if (currentVelocityY <= -m_landingFallSpeedThreshold)
        {
            m_isFalling = true;
            m_peakFallSpeed = Mathf.Max(m_peakFallSpeed, -currentVelocityY);
        }
        else if (m_isFalling)
        {
            // 落下状態から急減速（着地）した瞬間を検知
            bool hasStoppedFalling = currentVelocityY > -0.6f;
            if (hasStoppedFalling)
            {
                if (isNearFogNow && m_landingCooldownTimer <= 0.0f)
                {
                    TriggerLandingBlast(currentPosition, m_peakFallSpeed, controller);
                }

                m_isFalling = false;
                m_peakFallSpeed = 0.0f;
            }
        }

        m_wasNearFog = isNearFogNow;
    }

    /// <summary>
    /// 離陸時の足元吹き飛ばしをコントローラーへ発行します。
    /// </summary>
    private void TriggerTakeoffBlast(Vector3 position, float upwardSpeed, GroundFogController controller)
    {
        float intensity = Mathf.Clamp01(upwardSpeed / Mathf.Max(m_takeoffVelocityThreshold * 2.5f, 1.0f));
        float radius = Mathf.Lerp(m_takeoffBlastRadius * 0.75f, m_takeoffBlastRadius * 1.25f, intensity);
        float strength = Mathf.Lerp(m_takeoffBlastStrength * 0.7f, m_takeoffBlastStrength * 1.35f, intensity);
        float densityClear = m_takeoffDensityClear * (0.6f + 0.4f * intensity);

        controller.TriggerBlast(position, radius, strength, densityClear);
        m_takeoffCooldownTimer = JUMP_EVENT_COOLDOWN;
    }

    /// <summary>
    /// 着地時の落下勢いに比例した吹き飛ばしをコントローラーへ発行します。
    /// </summary>
    private void TriggerLandingBlast(Vector3 position, float impactSpeed, GroundFogController controller)
    {
        float span = Mathf.Max(m_maxLandingReferenceSpeed - m_landingFallSpeedThreshold, 0.5f);
        float intensity = Mathf.Clamp01((impactSpeed - m_landingFallSpeedThreshold) / span);

        float radius = Mathf.Lerp(m_landingBlastRadius * 0.65f, m_landingBlastRadius * 1.65f, intensity);
        float strength = Mathf.Lerp(m_landingBlastStrength * 0.55f, m_landingBlastStrength * 1.85f, intensity);
        float densityClear = Mathf.Lerp(m_landingDensityClear * 0.5f, m_landingDensityClear, intensity);

        controller.TriggerBlast(position, radius, strength, densityClear);
        m_landingCooldownTimer = JUMP_EVENT_COOLDOWN;
    }

    /// <summary>
    /// オブジェクトのワールド空間Y範囲を軽量に取得します。
    /// </summary>
    private void GetVerticalBounds(out float minY, out float maxY)
    {
        if (m_useColliderBounds && m_targetCollider != null)
        {
            Bounds bounds = m_targetCollider.bounds;
            minY = bounds.min.y;
            maxY = bounds.max.y;
            return;
        }

        float posY = transform.position.y;
        minY = posY + m_manualHeightRange.x;
        maxY = posY + m_manualHeightRange.y;
    }

    /// <summary>
    /// アタッチされたコライダーの種類に応じて正確な形状パラメータを算出します。
    /// </summary>
    private void GetShapeFromCollider(
        out Vector2 centerXZ,
        out Vector2 halfExtents,
        out GroundFogShapeType shapeType,
        out float minY,
        out float maxY)
    {
        Bounds worldBounds = m_targetCollider.bounds;
        minY = worldBounds.min.y;
        maxY = worldBounds.max.y;

        if (m_targetCollider is BoxCollider boxCollider)
        {
            Vector3 worldCenter = boxCollider.transform.TransformPoint(boxCollider.center);
            Vector3 lossyScale = boxCollider.transform.lossyScale;
            float halfX = Mathf.Abs(boxCollider.size.x * lossyScale.x) * 0.5f + m_extentPadding;
            float halfZ = Mathf.Abs(boxCollider.size.z * lossyScale.z) * 0.5f + m_extentPadding;

            centerXZ = new Vector2(worldCenter.x, worldCenter.z);
            halfExtents = new Vector2(Mathf.Max(halfX, MIN_EXTENT_SIZE), Mathf.Max(halfZ, MIN_EXTENT_SIZE));
            shapeType = GroundFogShapeType.BOX;
            return;
        }

        if (m_targetCollider is SphereCollider sphereCollider)
        {
            Vector3 worldCenter = sphereCollider.transform.TransformPoint(sphereCollider.center);
            Vector3 lossyScale = sphereCollider.transform.lossyScale;
            float maxScaleXZ = Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.z));
            float finalRadius = Mathf.Max(sphereCollider.radius * maxScaleXZ + m_extentPadding, MIN_EXTENT_SIZE);

            centerXZ = new Vector2(worldCenter.x, worldCenter.z);
            halfExtents = new Vector2(finalRadius, finalRadius);
            shapeType = GroundFogShapeType.CIRCLE;
            return;
        }

        if (m_targetCollider is CapsuleCollider capsuleCollider)
        {
            Vector3 worldCenter = capsuleCollider.transform.TransformPoint(capsuleCollider.center);
            Vector3 lossyScale = capsuleCollider.transform.lossyScale;
            float maxScaleXZ = Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.z));
            float finalRadius = Mathf.Max(capsuleCollider.radius * maxScaleXZ + m_extentPadding, MIN_EXTENT_SIZE);

            centerXZ = new Vector2(worldCenter.x, worldCenter.z);
            halfExtents = new Vector2(finalRadius, finalRadius);
            shapeType = GroundFogShapeType.CIRCLE;
            return;
        }

        // CharacterController やその他コライダー
        if (m_targetCollider is CharacterController characterController)
        {
            Vector3 worldCenter = characterController.transform.TransformPoint(characterController.center);
            Vector3 lossyScale = characterController.transform.lossyScale;
            float maxScaleXZ = Mathf.Max(Mathf.Abs(lossyScale.x), Mathf.Abs(lossyScale.z));
            float finalRadius = Mathf.Max(characterController.radius * maxScaleXZ + m_extentPadding, MIN_EXTENT_SIZE);

            centerXZ = new Vector2(worldCenter.x, worldCenter.z);
            halfExtents = new Vector2(finalRadius, finalRadius);
            shapeType = GroundFogShapeType.CIRCLE;
            return;
        }

        centerXZ = new Vector2(worldBounds.center.x, worldBounds.center.z);
        float extX = Mathf.Max(worldBounds.extents.x + m_extentPadding, MIN_EXTENT_SIZE);
        float extZ = Mathf.Max(worldBounds.extents.z + m_extentPadding, MIN_EXTENT_SIZE);
        halfExtents = new Vector2(extX, extZ);
        shapeType = GroundFogShapeType.BOX;
    }
}