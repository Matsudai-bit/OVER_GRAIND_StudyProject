using UnityEngine;

/// <summary>ダッシュ後と中断復帰後の通常ブースト移動を管理します。</summary>
public sealed class PlayerVRunningState : PlayerBoostRunningStateBase
{
    private const float DIRECTION_EPSILON = 0.0001f;
    private const float MIN_ACCELERATION_TIME = 0.01f;

    private readonly bool m_isDashHandoff;
    private readonly EffectHandle m_inheritedLoopEffect;
    private PlayerMoveParameters m_moveParameters;
    private PlayerBoostRank m_appliedRank;
    private Vector3 m_movingChargeStartDirection;
    private Vector3 m_forwardDirection;
    private bool m_isWaitingForMovingCharge;

    /// <summary>中断したブースト移動を再開します。</summary>
    public PlayerVRunningState() { }

    /// <summary>ダッシュから演出を引き継いで通常移動を開始します。</summary>
    /// <param name="loopEffect">ダッシュ中の継続エフェクト。</param>
    public PlayerVRunningState(EffectHandle loopEffect)
    {
        m_isDashHandoff = true;
        m_inheritedLoopEffect = loopEffect;
    }

    /// <summary>通常ブースト移動のパラメータと演出を準備します。</summary>
    protected override void OnStartState()
    {
        m_isWaitingForMovingCharge = false;
        m_appliedRank = Owner.CurrentBoostRank;
        m_moveParameters = Owner.BoostChargingParameterAsset.CreateStableBoostParameters(
            m_appliedRank, Owner.VBoostMovementParameterAsset);
        m_forwardDirection = m_isDashHandoff
            ? Owner.BoostDashDirection
            : Owner.Motor.HorizontalDirection;
        m_forwardDirection.y = 0.0f;
        if (m_forwardDirection.sqrMagnitude <= DIRECTION_EPSILON)
            m_forwardDirection = Owner.transform.forward;
        m_forwardDirection.y = 0.0f;
        m_forwardDirection.Normalize();

        bool isResumingSuspendedBoost =
            Owner.IsBoostSuspended &&
            !m_isDashHandoff;

        if (Owner.IsBoostSuspended)
        {
            Owner.IsBoostSuspended = false;
        }

        StartBoost(
            m_isDashHandoff,
            m_inheritedLoopEffect,
            isResumingSuspendedBoost);
    }

    /// <summary>再チャージ入力を確認し、通常ブースト移動を行います。</summary>
    protected override void UpdateBoostMovement()
    {
        if (m_appliedRank != Owner.CurrentBoostRank)
        {
            m_appliedRank = Owner.CurrentBoostRank;
            m_moveParameters = Owner.BoostChargingParameterAsset.CreateStableBoostParameters(
                m_appliedRank, Owner.VBoostMovementParameterAsset);
        }
        UpdateMovingChargeStartDirection();

        if (Owner.Monitor.IsGrounded &&
            m_isWaitingForMovingCharge &&
            Owner.InputReader.HasVBoostHoldStarted &&
            Owner.BoostChargingParameterAsset.CanStartMovingCharge(
                Owner.Motor.HorizontalSpeed) &&
            Owner.BoostChargingParameterAsset.HasLateralChargeInput(
                Owner.InputReader.MoveInput) &&
            Owner.BoostChargingParameterAsset.HasExceededFreeSteeringAngle(
                m_movingChargeStartDirection,
                Owner.Motor.HorizontalDirection) &&
            Owner.InputReader.ConsumeVBoostHoldStarted())
        {
            if (!TryCrossFadeBoostAudioTo(
                    PlayerAudioActionID.BOOST_CHARGING_MOVE))
            {
                PlayerAudioActionUtility.StopSequential(
                    Owner,
                    PlayerAudioActionID.V_RUNNING,
                    true);
            }

            Machine.ChangeState<
                PlayerDynamicChargeState>();

            return;
        }

        if (Owner.InputReader.HasMoveInput)
        {
            Owner.Motor.Move(
                Owner.InputReader.MoveInput,
                m_moveParameters,
                Time.fixedDeltaTime);
            Vector3 direction = Owner.Motor.HorizontalDirection;
            direction.y = 0.0f;
            if (direction.sqrMagnitude > DIRECTION_EPSILON)
                m_forwardDirection = direction.normalized;
            return;
        }

        float speed = Mathf.MoveTowards(
            Owner.Motor.HorizontalSpeed,
            m_moveParameters.MaxMoveSpeed,
            m_moveParameters.MaxMoveSpeed /
                Mathf.Max(MIN_ACCELERATION_TIME, m_moveParameters.TimeToMaxSpeed) *
                Time.fixedDeltaTime);
        Owner.Motor.MoveAtFixedWorldDirection(
            m_forwardDirection,
            speed,
            m_moveParameters.RotationSpeed,
            Time.fixedDeltaTime);
    }

    /// <summary>移動チャージ開始時の進行方向を保存します。</summary>
    private void UpdateMovingChargeStartDirection()
    {
        if (!Owner.InputReader.IsVBoostHeld)
        {
            m_isWaitingForMovingCharge = false;
            return;
        }

        if (m_isWaitingForMovingCharge ||
            !Owner.InputReader.ConsumeVBoostStarted())
            return;

        m_movingChargeStartDirection = Owner.Motor.HorizontalDirection;
        m_isWaitingForMovingCharge = true;
    }
}
