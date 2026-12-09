using UnityEngine;

/// <summary>
/// グラインド移動と離脱先への遷移を物理更新に合わせて管理します。
/// </summary>
public sealed class PlayerGrindingState
    : StateBase<PlayerStateMachineComponent>
{
    private const float MIN_BOOST_DURATION = 0.01f;
    // 搭乗中のレール
    private SplineRailInfo m_rail;

    // レールジャンプからの復帰か
    private readonly bool m_isResuming;

    // 復帰時のレール上位置
    private readonly float m_positionT;

    // 復帰時の進行方向
    private readonly int m_direction;

    // 復帰時の移動速度
    private readonly float m_speed;
    private readonly float m_resumedBoostGaugeRate;

    // グラインド開始済みか
    private bool m_hasStarted;

    // レール上で進行中のチャージ。
    private PlayerRailGrindCharge m_charge;
    private bool m_hasHandledChargePress;
    private int m_lastChargePressId;
    private bool m_isRailDashActive;
    private float m_speedBeforeCharge;

    // ForcesEscapeが無効なレール搭乗中に一時停止したPlayer CapsuleCollider
    private CapsuleCollider m_disabledPlayerCapsuleCollider;

    // 次の継続音へクロスフェード中で、
    // RAIL_GRINDINGの停止をController側へ任せているか
    private bool m_isAudioTransitionHandled;

    /// <summary>
    /// 通常のレール検出からグラインドを開始します。
    /// </summary>
    public PlayerGrindingState()
    {
    }

    /// <summary>
    /// 搭乗するレールを指定してグラインドを開始します。
    /// </summary>
    /// <param name="rail">搭乗するレール。</param>
    public PlayerGrindingState(
        SplineRailInfo rail)
    {
        m_rail = rail;
    }

    /// <summary>
    /// レールジャンプの着地点・方向・速度を引き継いで
    /// グラインドを再開します。
    /// </summary>
    /// <param name="rail">搭乗するレール。</param>
    /// <param name="positionT">レール上の位置。</param>
    /// <param name="direction">進行方向。</param>
    /// <param name="speed">グラインド速度。</param>
    public PlayerGrindingState(
        SplineRailInfo rail,
        float positionT,
        int direction,
        float speed)
    {
        m_rail = rail;
        m_positionT = positionT;
        m_direction = direction;
        m_speed = speed;
        m_isResuming = true;
    }

    /// <summary>キックバックで蓄積したゲージを使ってレール滑走を再開します。</summary>
    /// <param name="rail">復帰先のレール。</param>
    /// <param name="positionT">レール上の復帰位置。</param>
    /// <param name="direction">元の滑走方向。</param>
    /// <param name="speed">元の滑走速度。</param>
    /// <param name="boostGaugeRate">レール上の加速へ引き継ぐチャージ割合。</param>
    public PlayerGrindingState(
        SplineRailInfo rail, float positionT, int direction, float speed, float boostGaugeRate)
        : this(rail, positionT, direction, speed)
    {
        m_resumedBoostGaugeRate = Mathf.Clamp01(boostGaugeRate);
    }

    /// <summary>
    /// 搭乗先を確定し、グラインドアニメーションを開始します。
    /// </summary>
    protected override void OnStartState()
    {
        m_isAudioTransitionHandled = false;

        if (m_rail == null &&
            !m_isResuming)
        {
            m_rail =
                Owner.Monitor.HitRailInfo;
        }

        Owner.InputReader.ConsumeJumpPress();

        StartRailGrindingAudio();

        Owner.AnimationPresenter
            .PlayRailGrindAnimation();
    }

    /// <summary>
    /// 物理更新ごとにグラインド移動を更新し、
    /// 終了状態に応じて次のStateへ遷移します。
    /// </summary>
    protected override void OnFixedUpdate()
    {
        if (!m_hasStarted)
        {
            // 障害物との衝突で強制離脱しないレールでは、
            // グラインド中だけPlayerのCapsuleColliderを無効化します。
            if (m_rail != null &&
                !m_rail.ForcesEscape)
            {
                DisablePlayerCapsuleCollider();
            }

            if (m_isResuming)
            {
                Owner.GrindController.StartGrindAt(
                    m_rail,
                    m_positionT,
                    m_direction,
                    m_speed);

                if (m_resumedBoostGaugeRate > 0.0f && Owner.GrindController.IsGrinding)
                {
                    m_speedBeforeCharge = m_speed;
                    Owner.GrindController.SetGrindSpeed(GetRailDashSpeed(m_resumedBoostGaugeRate));
                    PlayerRailGrindChargeParameterAsset chargeParameters =
                        Owner.GrindController.ChargeParameterAsset;
                    float duration = chargeParameters != null
                        ? chargeParameters.DashDuration
                        : Owner.VBoostMovementParameterAsset.StableBoostDuration;
                    Owner.SetBoostGaugeDepletionRate(1.0f /
                        Mathf.Max(MIN_BOOST_DURATION, duration));
                    m_isRailDashActive = true;
                }
            }
            else
            {
                Owner.GrindController.StartGrind(
                    m_rail);
            }

            m_hasStarted = true;
        }

        UpdateRailCharge();
        UpdateRailDashGauge();

        // レール終端で離脱した場合も接線方向を引き継ぎます。
        Vector3 travelDirection = Owner.GrindController.GetTravelDirection();
        Owner.GrindController.UpdateGrind(
            Time.fixedDeltaTime);

        if (Owner.GrindController.IsGrinding)
        {
            return;
        }

        RestorePlayerCapsuleCollider();

        if (m_charge != null && !Owner.GrindController.IsCollisionExiting)
        {
            if (m_charge.ChargeRate >= Owner.BoostChargingParameterAsset.MinBoostChargeRate)
            {
                CompleteChargeDash(travelDirection);
                m_isAudioTransitionHandled = PlayerAudioActionUtility.CrossFadeSequential(
                    Owner,
                    PlayerAudioActionID.RAIL_GRINDING,
                    PlayerAudioActionID.V_RUNNING);
                Owner.RequestRailStateChange<PlayerBoostDashingState>();
                return;
            }
            DiscardIncompleteRailCharge();
        }

        // 障害物との衝突によるレール離脱
        if (Owner.GrindController.IsCollisionExiting)
        {
            Owner.RequestRailStateChange<
                PlayerRailExitingState>();

            return;
        }

        // Keep the original launch and landing behavior at sloped endpoints.
        // Only a flat endpoint returns directly to regular movement.
        if (Owner.GrindController.DidReachRailEnd &&
            !Owner.GrindController.DidReachSlopedRailEnd)
        {
            if (Owner.Monitor.IsGrounded)
            {
                Owner.RequestRailStateChange<PlayerIdlingState>();
            }
            else
            {
                Owner.RequestRailStateChange<PlayerJumpAirborneState>();
            }

            return;
        }

        // 攻撃入力を維持した状態でレールを抜けた場合
        if (Owner.InputReader.IsAttackHeld)
        {
            Owner.RequestRailStateChange<
                PlayerRailExitingState>(
                true);

            return;
        }

        // 通常のレール終了
        Owner.RequestRailStateChange<
            PlayerRailExitingState>();
    }

    /// <summary>
    /// グラインドState終了時に
    /// グラインドアニメーションを停止します。
    /// </summary>
    protected override void OnExitState()
    {
        if (m_charge != null)
            Owner.VGaugePlaceModel.SetGaugeRate(0.0f);
        Owner.VGaugePlaceModel.EndCharging();
        m_isRailDashActive = false;
        m_charge = null;
        RestorePlayerCapsuleCollider();

        if (!m_isAudioTransitionHandled)
        {
            PlayerAudioActionUtility.StopSequential(
                Owner,
                PlayerAudioActionID.RAIL_GRINDING);
        }

        Owner.AnimationPresenter
            .StopRailGrindAnimation();
    }

    /// <summary>
    /// レール移動音を開始します。
    /// 歩行音が継続している場合は、
    /// walk_Loopからrail_Inへクロスフェードします。
    /// </summary>
    private void StartRailGrindingAudio()
    {
        if (PlayerAudioActionUtility.IsSequentialPlaying(
                Owner,
                PlayerAudioActionID.RAIL_GRINDING))
        {
            return;
        }

        if (PlayerAudioActionUtility.IsSequentialPlaying(
                Owner,
                PlayerAudioActionID.WALKING))
        {
            bool hasCrossFaded =
                PlayerAudioActionUtility.CrossFadeSequential(
                    Owner,
                    PlayerAudioActionID.WALKING,
                    PlayerAudioActionID.RAIL_GRINDING);

            if (hasCrossFaded)
            {
                return;
            }

            PlayerAudioActionUtility.StopSequential(
                Owner,
                PlayerAudioActionID.WALKING,
                true);
        }

        PlayerAudioActionUtility.PlaySequential(
            Owner,
            PlayerAudioActionID.RAIL_GRINDING);
    }

    /// <summary>Cancel the current charge and restore normal rail-jump speed.</summary>
    public void CancelChargeForRailJump()
    {
        m_isAudioTransitionHandled =
            PlayerAudioActionUtility.CrossFadeSequential(
                Owner,
                PlayerAudioActionID.RAIL_GRINDING,
                PlayerAudioActionID.RAIL_JUMPING);

        if (m_charge == null) return;

        Owner.GrindController.SetGrindSpeed(m_charge.StartSpeed);
        Owner.VGaugePlaceModel.EndCharging();
        m_charge = null;
        Owner.IsBoostSuspended = false;
        Owner.CarriedBoostGaugeRate = 0.0f;
        Owner.SuspendedBoostGaugeRate = 0.0f;
        Owner.SetBoostGaugeDepletionRate(0.0f);
        Owner.VGaugePlaceModel.SetGaugeRate(0.0f);
        Owner.InputReader.SuppressRailChargeUntilRelease();
        Owner.InputReader.DiscardVBoostPendingInput();
    }

    /// <summary>入力とチャージ量を更新し、解放時はレール速度をダッシュ速度へ変更します。</summary>
    private void UpdateRailCharge()
    {
        var controller = Owner.GrindController;
        var input = Owner.InputReader;
        var parameters = controller.ChargeParameterAsset;
        if (parameters == null || !controller.IsGrinding) return;

        // 搭乗前のStateが開始フラグを消費していても、押下IDは維持されます。
        if (m_charge == null && input.CanStartRailCharge &&
            (!m_hasHandledChargePress || m_lastChargePressId != input.VBoostPressId))
        {
            m_hasHandledChargePress = true;
            m_lastChargePressId = input.VBoostPressId;
            input.ConsumeVBoostStarted();
            Owner.IsBoostSuspended = false;
            m_isRailDashActive = false;
            m_charge = new PlayerRailGrindCharge(parameters, controller.CurrentSpeed, Owner.BoostChargingParameterAsset);
            Owner.VGaugePlaceModel.SetChargingRate(0.0f);
        }

        if (m_charge == null) return;
        if (!input.IsVBoostHeld)
        {
            input.ConsumeVBoostReleased();
            if (m_charge.ChargeRate < Owner.BoostChargingParameterAsset.MinBoostChargeRate)
            {
                DiscardIncompleteRailCharge();
                return;
            }
            m_speedBeforeCharge = m_charge.StartSpeed;
            controller.SetGrindSpeed(GetRailDashSpeed(m_charge.ChargeRate));
            Owner.CarriedBoostGaugeRate = m_charge.ChargeRate;
            Owner.SuspendedBoostGaugeRate = m_charge.ChargeRate;
            Owner.VGaugePlaceModel.EndCharging();
            Owner.SetBoostGaugeDepletionRate(1.0f / parameters.DashDuration);
            Owner.VGaugePlaceModel.SetGaugeRate(m_charge.ChargeRate);
            Owner.IsBoostSuspended = true;
            m_isRailDashActive = true;
            m_charge = null;
            return;
        }

        m_charge.UpdateCharge(controller, Time.fixedDeltaTime);
        Owner.VGaugePlaceModel.SetChargingRate(m_charge.ChargeRate);
        Owner.VGaugePlaceModel.SetGaugeRate(m_charge.ChargeRate);
    }

    /// <summary>共通のブースト開始閾値に満たないレールチャージを破棄します。</summary>
    private void DiscardIncompleteRailCharge()
    {
        Owner.GrindController.SetGrindSpeed(m_charge.StartSpeed);
        Owner.CarriedBoostGaugeRate = 0.0f;
        Owner.SuspendedBoostGaugeRate = 0.0f;
        Owner.VGaugePlaceModel.SetChargingRate(0.0f);
        Owner.VGaugePlaceModel.EndCharging();
        Owner.VGaugePlaceModel.SetGaugeRate(0.0f);
        m_charge = null;
    }

    /// <summary>現在のチャージランクに対応する初期ブースト速度を取得します。</summary>
    private float GetRailDashSpeed(float rate)
    {
        PlayerBoostRank rank = Owner.BoostChargingParameterAsset.GetBoostRank(rate);
        return Owner.BoostChargingParameterAsset.CreateInitialBoostParameters(
            rank, Owner.VBoostMovementParameterAsset).MaxMoveSpeed;
    }

    /// <summary>レールダッシュのゲージ残量を同期し、ランクに応じた速度を更新します。</summary>
    private void UpdateRailDashGauge()
    {
        if (!m_isRailDashActive || !Owner.GrindController.IsGrinding) return;

        // 残量はPlayerStateMachineComponentの共通更新で消費されます。
        Owner.CarriedBoostGaugeRate = Owner.SuspendedBoostGaugeRate;
        if (Owner.SuspendedBoostGaugeRate > 0.0f)
        {
            Owner.GrindController.SetGrindSpeed(GetRailDashSpeed(Owner.SuspendedBoostGaugeRate));
            return;
        }

        m_isRailDashActive = false;
        Owner.GrindController.SetGrindSpeed(m_speedBeforeCharge);
    }

    /// <summary>保持中のチャージ量をレール接線方向のブーストダッシュへ引き継ぎます。</summary>
    /// <param name="direction">レール上の進行方向。</param>
    private void CompleteChargeDash(Vector3 direction)
    {
        Owner.BoostDashDirection = direction;
        Owner.CarriedBoostGaugeRate = m_charge.ChargeRate;
        Owner.SuspendedBoostGaugeRate = m_charge.ChargeRate;
        Owner.VGaugePlaceModel.EndCharging();
        Owner.IsBoostSuspended = false;
        Owner.InputReader.ConsumeVBoostReleased();
        m_charge = null;
    }

    /// <summary>
    /// ForcesEscapeが無効なレールの走行中に、
    /// PlayerのCapsuleColliderを一時的に無効化します。
    /// </summary>
    private void DisablePlayerCapsuleCollider()
    {
        if (m_disabledPlayerCapsuleCollider != null)
        {
            return;
        }

        if (!Owner.gameObject.TryGetComponent(
                out CapsuleCollider capsuleCollider) ||
            !capsuleCollider.enabled)
        {
            return;
        }

        m_disabledPlayerCapsuleCollider =
            capsuleCollider;

        m_disabledPlayerCapsuleCollider.enabled =
            false;
    }

    /// <summary>
    /// グラインド中に無効化したPlayerのCapsuleColliderを復元します。
    /// </summary>
    private void RestorePlayerCapsuleCollider()
    {
        if (m_disabledPlayerCapsuleCollider == null)
        {
            return;
        }

        m_disabledPlayerCapsuleCollider.enabled =
            true;

        m_disabledPlayerCapsuleCollider =
            null;
    }
}
