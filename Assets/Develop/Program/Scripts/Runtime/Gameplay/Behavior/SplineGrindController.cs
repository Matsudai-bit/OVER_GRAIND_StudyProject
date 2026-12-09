using UnityEngine;
using UnityEngine.Splines;
using Unity.Mathematics;

/// <summary>
/// レールに沿ったグラインド移動と、終端・ジャンプ・衝突による離脱を制御します。
/// </summary>
[RequireComponent(typeof(Rigidbody))]

public class SplineGrindController : MonoBehaviour
{
    private const float SLOPED_RAIL_VERTICAL_COMPONENT_THRESHOLD = 0.01f;
    [SerializeField, Header("Parameter Asset")]
    private SplineGrindControllerParameterAsset m_parameterAsset;

    [SerializeField] private PlayerRailGrindChargeParameterAsset m_chargeParameterAsset;

    /// <summary>レールチャージの設定を取得します。</summary>
    public PlayerRailGrindChargeParameterAsset ChargeParameterAsset => m_chargeParameterAsset;

    [Header("Movement Settings")]
    [SerializeField] private float baseGrindSpeed = 15f; // 基本速度
    [SerializeField] private float maxGrindSpeed = 40f;  // 最高速度
    [SerializeField] private float exitSpeedScale = 1.0f;

    [Header("Collision Exit Settings")]
    [SerializeField, Min(0f)] private float collisionExitUpSpeed = 3f;
    [SerializeField, Min(0f)] private float collisionExitSideSpeed = 4f;
    [SerializeField, Min(0f)] private float collisionExitAwaySpeed = 0.75f;

    [SerializeField, Min(0f)] private float collisionExitLandingDelay = 0.15f;

    // レール離脱後にCollision Ignoreを最低維持する時間
    [SerializeField, Min(0.0f), Tooltip("レール離脱後、離脱元レールとの衝突Ignoreを最低維持する時間（秒）。")]
    private float railCollisionReleaseDelay = 0.2f;

    [SerializeField, Min(0f), Tooltip("衝突地点から横へ離れるまで移動を補助する距離（m）です。")]
    private float collisionExitSideDistance = 2f;
    [SerializeField, Min(0f), Tooltip("壁などで離脱できない場合に、移動補助を終了する上限時間（秒）です。")]
    private float collisionExitAssistDuration = 1f;

    private Vector3 collisionExitStartPosition;
    private Vector3 collisionExitSideDirection;
    private Vector3 collisionExitHorizontalVelocity;
    private float collisionExitAssistElapsed;

    public bool IsCollisionExiting { get; private set; }
    /// <summary>Whether the most recent grind ended at the rail endpoint.</summary>
    public bool DidReachRailEnd { get; private set; }
    /// <summary>Whether the last rail endpoint has a vertical tangent.</summary>
    public bool DidReachSlopedRailEnd { get; private set; }
    public bool IsCollisionExitSeparating => IsCollisionExiting &&
        collisionExitAssistElapsed < collisionExitAssistDuration &&
        Vector3.Dot(transform.position - collisionExitStartPosition, collisionExitSideDirection) <
            collisionExitSideDistance;
    public float CollisionExitLandingDelay => collisionExitLandingDelay;

    /// <summary>
    /// 衝突による離脱状態を終了し、レールへの搭乗を再び許可します。
    /// </summary>
    public void FinishCollisionExit()
    {
        IsCollisionExiting = false;
    }

    /// <summary>被弾から復帰した際、レール離脱中の再搭乗制限と衝突無視を解除します。</summary>
    public void RestoreBoardingAfterHit()
    {
        FinishCollisionExit();
        collisionExitRail = null;
        m_attackExitRail = null;
        m_motor?.RestoreRailCollisions();
    }

    // 現在の状態管理
    public bool IsGrinding { get; private set; } = false;

    /// <summary>離脱元のレールから離れるまで、同じレールへの再搭乗を抑制します。</summary>
    /// <param name="rail">離脱元のレール。</param>
    public void BlockRailUntilSeparated(SplineRailInfo rail)
    {
        collisionExitRail = rail;
    }

    private Rigidbody m_rb;
    private PlayerMotor m_motor;
    private PlayerElectricDamageController m_electricDamageController;

    [SerializeField, Min(0f), Tooltip("レールからプレイヤー原点までの高さ（m）。")]
    private float rideHeight = 2.4f;

    /// <summary>ジャンプへ引き継ぐレールを取得します。</summary>
    public SplineRailInfo CurrentRail => currentRail;
    /// <summary>ジャンプへ引き継ぐスプライン位置を取得します。</summary>
    public float CurrentPositionT => currentT;
    /// <summary>ジャンプへ引き継ぐ進行方向を取得します。</summary>
    public int Direction => directionFactor;
    /// <summary>ジャンプへ引き継ぐ滑走速度を取得します。</summary>
    public float CurrentSpeed => currentSpeed;

    /// <summary>レール上の移動速度を更新します。</summary>
    /// <param name="speed">新しい移動速度。</param>
    public void SetGrindSpeed(float speed)
    {
        if (IsGrinding) currentSpeed = Mathf.Max(0.0f, speed);
    }

    /// <summary>現在のレール接線に沿った進行方向を取得します。</summary>
    /// <returns>進行方向。レールが無効ならプレイヤーの前方。</returns>
    public Vector3 GetTravelDirection()
    {
        if (currentRail == null || currentRail.Container == null)
            return transform.forward;

        Vector3 tangent = currentRail.Container.EvaluateTangent(Mathf.Clamp01(currentT));
        return tangent.sqrMagnitude > 0.0001f
            ? tangent.normalized * directionFactor
            : transform.forward;
    }
    /// <summary>レールからプレイヤー原点までの高さを取得します。</summary>
    public float RideHeight => Mathf.Max(0f, rideHeight);
    private PlayerMonitor m_monitor;
    private PlayerInputReader m_inputReader;
    private SplineRailInfo currentRail;
    private SplineRailInfo collisionExitRail;
    private SplineRailInfo m_attackExitRail;
    private int railLayer;

    /// <summary>
    /// 離脱中および衝突直後の同じレールへの再搭乗を防ぎます。
    /// </summary>
    public bool CanStartGrind(SplineRailInfo rail)
    {
        if (!CanUseRail(rail) ||
            IsCollisionExiting ||
            rail == collisionExitRail ||
            (rail == m_attackExitRail && m_inputReader != null && m_inputReader.IsAttackHeld))
        {
            return false;
        }

        // 離脱元RailとのCollision Ignoreが残っている間は、
        // PlayerMonitorが検出しても通常搭乗させない。
        if (m_motor != null &&
            m_motor.IsRailCollisionIgnored(
                rail))
        {
            return false;
        }

        return true;
    }

    /// <summary>
    /// レールデータ自体がグラインドに使用可能か確認します。
    /// </summary>
    private bool CanUseRail(
        SplineRailInfo rail)
    {
        return isActiveAndEnabled &&
               rail != null &&
               rail.isActiveAndEnabled &&
               rail.Container != null &&
               rail.Container.Splines.Count > 0 &&
               rail.Container.Splines[0].Count >= 2;
    }

    [DebugParameterField]
    private float currentT = 0f;       // 0.0 ~ 1.0 の進捗率
    [DebugParameterField]
    private float splineLength = 0f;   // レールの総延長（メートル）
    [DebugParameterField]
    private float currentSpeed = 0f;   // 現在のプレイヤーのリアルタイム速度
    [DebugParameterField]
    private int directionFactor = 1;   // 1 = 順方向, -1 = 逆方向

    /// <summary>
    /// 移動とレール接触確認に使用するコンポーネントを取得します。
    /// </summary>
    private void Awake()
    {
        ApplyParameterAsset();

        m_rb = GetComponent<Rigidbody>();
        m_motor = GetComponent<PlayerMotor>();
        m_electricDamageController = GetComponent<PlayerElectricDamageController>();
        m_monitor = GetComponent<PlayerMonitor>();
        m_inputReader = GetComponent<PlayerInputReader>();
        railLayer = LayerMask.NameToLayer("Rail");
    }

    /// <summary>
    /// 衝突後に元のレールから離れたことを確認します。移動は物理更新側で行います。
    /// </summary>
    void Update()
    {
        // Re-enable the departed rail after the attack input is released.
        if (m_attackExitRail != null && (m_inputReader == null || !m_inputReader.IsAttackHeld))
        {
            m_attackExitRail = null;
        }

        // Re-arm boarding only after leaving the rail that caused the collision exit.
        if (collisionExitRail != null && m_monitor != null &&
            (!m_monitor.IsRailed || m_monitor.HitRailInfo != collisionExitRail))
        {
            collisionExitRail = null;
        }

    }

    /// <summary>
    /// レールへの搭乗処理（トリガー衝突時などに外部から呼ぶ）
    /// </summary>
    public void StartGrind(SplineRailInfo rail)
    {
        if (!CanStartGrind(rail) || m_motor == null || !m_motor.IsInitialized) return;
        using (var spline = new NativeSpline(rail.Container.Splines[0], rail.Container.transform.localToWorldMatrix))
        {
            if (spline.GetLength() <= Mathf.Epsilon) return;
            // プレイヤー原点の高さを引き、坂でも搭乗位置を前方へずらしません。
            Vector3 railPosition = m_rb.position - Vector3.up * RideHeight;
            SplineUtility.GetNearestPoint(spline, (float3)railPosition, out _, out float nearestT);
            Vector3 tangent =
        spline.EvaluateTangent(
            nearestT);

            int direction;

            if (rail.LockBoardingDirection)
            {
                /*
                 * 搭乗した向きには関係なく、
                 * レール側で指定した方向へ進ませます。
                 */
                direction =
                    rail.UseReverseDirection
                        ? -1
                        : 1;
            }
            else
            {
                Vector3 playerForward =
                    m_rb.rotation *
                    Vector3.forward;

                direction =
                    Vector3.Dot(
                        tangent,
                        playerForward) >= 0.0f
                        ? 1
                        : -1;
            }

            StartGrindAt(
                rail,
                nearestT,
                direction,
                baseGrindSpeed *
                rail.SpeedMultiplier);
        }
    }

    /// <summary>着地済みのレール上の位置・方向・速度から滑走を再開します。</summary>
    public void StartGrindAt(
        SplineRailInfo rail,
        float positionT,
        int direction,
        float speed)
    {
        if (!CanUseRail(rail) ||
            m_motor == null ||
            !m_motor.IsInitialized)
        {
            return;
        }

        // 通常搭乗・Rail Jump復帰のどちらでも、
        // 搭乗中は対象RailとのCollision Ignoreを保持する。
        if (!m_motor.BeginRailCollisionIgnore(
                rail))
        {
            return;
        }

        currentRail = rail;

        currentT =
            Mathf.Clamp01(
                positionT);

        directionFactor =
            direction >= 0
                ? 1
                : -1;

        currentSpeed =
            Mathf.Max(
                0.0f,
                speed);

        IsGrinding = true;
        DidReachRailEnd = false;
        DidReachSlopedRailEnd = false;

        m_motor.BeginRailMotion();
    }

    /// <summary>
    /// ジャンプなど外部からの要求によってグラインドを終了します。
    /// </summary>
    public void StopGrind()
    {
        // ジャンプからの着地は同じレールに戻れるよう、終端の再搭乗制限を付けません。
        ExitGrind(false);
    }

    /// <summary>コンポーネント無効化時に物理設定を復元します。</summary>
    private void OnDisable()
    {
        StopGrind();
    }

    /// <summary>PlayerのFixedUpdateから一度だけ呼び、Rigidbodyで滑走します。</summary>
    /// <param name="deltaTime">物理更新時間。</param>
    public void UpdateGrind(float deltaTime)
    {
        if (!IsGrinding) return;
        if (currentRail == null || !currentRail.isActiveAndEnabled || currentRail.Container == null ||
            currentRail.Container.Splines.Count == 0 || currentRail.Container.Splines[0].Count < 2)
        {
            ExitGrind(false);
            return;
        }

        using (var spline = new NativeSpline(currentRail.Container.Splines[0],
            currentRail.Container.transform.localToWorldMatrix))
        {
            splineLength = spline.GetLength();
            if (splineLength <= Mathf.Epsilon)
            {
                ExitGrind(false);
                return;
            }
            float travelSpeed = m_electricDamageController != null
                ? m_electricDamageController.GetMaximumSpeed(currentSpeed) : currentSpeed;
            Vector3 nextPosition = spline.GetPointAtLinearDistance(
                currentT, travelSpeed * directionFactor * deltaTime, out float nextT);
            if ((directionFactor > 0 && nextT >= 1f) || (directionFactor < 0 && nextT <= 0f))
            {
                ExitGrind(true);
                return;
            }
            currentT = nextT;
            Vector3 forward = ((Vector3)spline.EvaluateTangent(currentT)).normalized * directionFactor;
            if (!m_motor.TryMoveAlongRail(nextPosition + Vector3.up * RideHeight, forward,
                deltaTime, currentRail.ForcesEscape, out RaycastHit obstacle))
                ExitGrindOnCollision(obstacle.normal);
        }
    }

    /// <summary>
    /// 自身・トリガー・レール以外の衝突対象かを判定します。
    /// </summary>
    private bool IsObstacle(Collider other)
    {
        return other != null && !other.isTrigger &&
            other.attachedRigidbody != m_rb &&
            !IsRailCollider(other);
    }

    /// <summary>
    /// レールのコンポーネント・レイヤー・タグを親階層まで確認します。
    /// </summary>
    private bool IsRailCollider(Collider other)
    {
        // 見た目や当たり判定が別の子オブジェクトでもレール自身を障害物にしません。
        for (Transform target = other.transform; target != null; target = target.parent)
        {
            if (target.gameObject.layer == railLayer || target.CompareTag("Rail") ||
                target.TryGetComponent<SplineRailInfo>(out _)) return true;
        }
        return false;
    }

    /// <summary>
    /// 新しく接触した障害物に対してレール離脱を判定します。
    /// </summary>
    private void OnCollisionEnter(Collision collision)
    {
        HandleGrindCollision(collision);
    }

    /// <summary>
    /// 既に接触している障害物に対してもレール離脱を判定します。
    /// </summary>
    private void OnCollisionStay(Collision collision)
    {
        HandleGrindCollision(collision);
    }

    /// <summary>
    /// グラインド中の障害物接触から法線を取得して離脱します。
    /// </summary>
    private void HandleGrindCollision(Collision collision)
    {
        if (!IsGrinding || !currentRail.ForcesEscape) return;

        // 複合コライダーでは接触点ごとに相手を確認し、レールの接触点を除外します。
        for (int i = 0; i < collision.contactCount; i++)
        {
            ContactPoint contact = collision.GetContact(i);
            if (!IsObstacle(contact.otherCollider)) continue;
            AttackReactiveInteractObject dynamicObject =
                contact.otherCollider.GetComponentInParent<AttackReactiveInteractObject>();
            if (dynamicObject != null &&
                dynamicObject.TryPushAlongRail(m_motor.RailVelocity)) continue;
            ExitGrindOnCollision(contact.normal);
            return;
        }
    }

    /// <summary>
    /// 障害物への衝突時にレールの横へ浮き上がる初速を与えます。
    /// </summary>
    private void ExitGrindOnCollision(Vector3 normal)
    {
        // レール進行方向に対して横へ離脱し、敵側に押し込まない向きを選びます。
        Vector3 travelDirection = currentRail.Container.EvaluateTangent(Mathf.Clamp01(currentT));
        travelDirection = Vector3.ProjectOnPlane(travelDirection * directionFactor, Vector3.up);
        Vector3 sideDirection = travelDirection.sqrMagnitude > 0.0001f
            ? Vector3.Cross(Vector3.up, travelDirection).normalized
            : Vector3.ProjectOnPlane(transform.right, Vector3.up).normalized;
        if (sideDirection.sqrMagnitude < 0.0001f) sideDirection = Vector3.right;
        Vector3 awayDirection = Vector3.ProjectOnPlane(normal, Vector3.up).normalized;
        if (awayDirection.sqrMagnitude > 0.0001f)
        {
            // 大きな敵の正面でも、敵の面へ向かず面に沿って横へ抜ける方向を選びます。
            Vector3 surfaceSide = Vector3.Cross(Vector3.up, awayDirection).normalized;
            if (Vector3.Dot(surfaceSide, sideDirection) < 0f) surfaceSide = -surfaceSide;
            // 端への接触で既に敵から離れる向きなら、従来の横方向を維持します。
            if (Vector3.Dot(sideDirection, awayDirection) < 0f) sideDirection = -sideDirection;
            if (Vector3.Dot(sideDirection, awayDirection) < 0.5f) sideDirection = surfaceSide;
        }

        collisionExitRail = currentRail;
        ExitGrind(false);
        IsCollisionExiting = true;

        collisionExitStartPosition = transform.position;
        collisionExitSideDirection = sideDirection;
        collisionExitAssistElapsed = 0f;
        collisionExitHorizontalVelocity = sideDirection * collisionExitSideSpeed +
            awayDirection * collisionExitAwaySpeed;
        Vector3 velocity = Vector3.up * collisionExitUpSpeed + collisionExitHorizontalVelocity;
        float inwardSpeed = Vector3.Dot(velocity, normal);
        if (inwardSpeed < 0f)
        {
            velocity -= normal * inwardSpeed;
        }
        m_rb.linearVelocity = velocity;
    }

    /// <summary>
    /// 離脱距離を確保するまで横速度を補助し、上下の速度は物理挙動に任せます。
    /// </summary>
    public void UpdateCollisionExit(float deltaTime)
    {
        if (!IsCollisionExiting) return;
        if (IsCollisionExitSeparating)
        {
            // 摩擦や大きな敵への接触で横の初速を失っても、重力を保ったまま離脱を続けます。
            Vector3 velocity = collisionExitHorizontalVelocity;
            velocity.y = m_rb.linearVelocity.y;
            m_rb.linearVelocity = velocity;
        }
        collisionExitAssistElapsed += deltaTime;
    }

    /// <summary>
    /// レールからの離脱処理
    /// </summary>
    private void ExitGrind(
        bool isEndOfRail)
    {
        if (!IsGrinding)
        {
            return;
        }

        SplineRailInfo exitingRail =
            currentRail;

        // Keep an air attack from snapping back onto the rail it just left.
        m_attackExitRail = exitingRail;

        Vector3 exitVelocity =
            m_motor != null
                ? m_motor.RailVelocity
                : Vector3.zero;
        bool isSlopedRailEnd = false;

        if (exitingRail != null &&
            exitingRail.Container != null &&
            exitingRail.Container.Splines.Count > 0 &&
            exitingRail.Container.Splines[0].Count >= 2)
        {
            Vector3 tangent =
                exitingRail.Container.EvaluateTangent(
                    Mathf.Clamp01(
                        currentT));

            exitVelocity =
                tangent.normalized *
                currentSpeed *
                directionFactor;
            isSlopedRailEnd =
                Mathf.Abs(tangent.normalized.y) >
                SLOPED_RAIL_VERTICAL_COMPONENT_THRESHOLD;

            Debug.Log(
    $"[RailExit] " +
    $"T={currentT:F3}, " +
    $"DirectionFactor={directionFactor}, " +
    $"Tangent={tangent.normalized:F3}, " +
    $"Speed={currentSpeed:F3}, " +
    $"ExitVelocity={exitVelocity:F3}");

            Debug.DrawRay(
    transform.position,
    tangent.normalized
    * 5.0f,
    Color.blue,
    3.0f);

            Debug.DrawRay(
                transform.position,
                exitVelocity.normalized * 5.0f,
                Color.red,
                3.0f);
        }

        if (isEndOfRail)
        {
            collisionExitRail =
                exitingRail;
        }

        DidReachRailEnd = isEndOfRail;
        DidReachSlopedRailEnd = isEndOfRail && isSlopedRailEnd;
        IsGrinding = false;
        currentRail = null;

        if (m_motor == null)
        {
            return;
        }

        // RailとのCollision Ignoreは保持したまま通常物理へ戻す。
        m_motor.EndRailMotion(
            exitVelocity);

        // 次のPhysics Simulation以降で分離確認を開始する。
        m_motor.RequestRailCollisionRelease(
            railCollisionReleaseDelay);
    }
    // railCollisionReleaseDelay は専用の離脱Collision設定です。
    // ParameterAssetへ移行する場合は対応プロパティを追加してください。

    /// <summary>Applies the assigned parameter asset.</summary>
    private void ApplyParameterAsset()
    {
        if (m_parameterAsset == null) return;
        baseGrindSpeed = m_parameterAsset.BaseGrindSpeed;
        maxGrindSpeed = m_parameterAsset.MaxGrindSpeed;
        exitSpeedScale = m_parameterAsset.ExitSpeedScale;
        collisionExitUpSpeed = m_parameterAsset.CollisionExitUpSpeed;
        collisionExitSideSpeed = m_parameterAsset.CollisionExitSideSpeed;
        collisionExitAwaySpeed = m_parameterAsset.CollisionExitAwaySpeed;
        collisionExitLandingDelay = m_parameterAsset.CollisionExitLandingDelay;
        collisionExitSideDistance = m_parameterAsset.CollisionExitSideDistance;
        collisionExitAssistDuration = m_parameterAsset.CollisionExitAssistDuration;
        rideHeight = m_parameterAsset.RideHeight;
    }

}
