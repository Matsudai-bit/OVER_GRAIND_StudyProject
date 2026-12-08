using UnityEngine;

/// <summary>爆発離脱、スローモーション中の再チャージ、着地後のダッシュを制御します。</summary>
public sealed class PlayerKickbackState : StateBase<PlayerStateMachineComponent>
{
    private PlayerKickbackController m_kickback;
    private PlayerKickbackParameterAsset.RankSettings m_settings;
    private float m_elapsedTime;
    private bool m_hasStartedCharge;
    private bool m_isFinishing;

    /// <summary>ゲージ消費、爆発、離脱、時間制御を開始します。</summary>
    protected override void OnStartState()
    {
        m_kickback = Owner.GetComponent<PlayerKickbackController>();
        if (m_kickback == null || !m_kickback.IsConfigured)
        {
            Machine.ChangeState<PlayerIdlingState>();
            return;
        }

        PlayerBoostRank rank = Owner.CurrentBoostRank;
        m_settings = m_kickback.GetSettings(rank);
        Owner.InputReader.SuppressJumpUntilRelease();
        Owner.InputReader.DiscardVBoostPendingInput();
        Owner.IsBoostSuspended = false;
        Owner.SetBoostGaugeDepletionRate(0.0f);
        Owner.CarriedBoostGaugeRate = 0.0f;
        Owner.SuspendedBoostGaugeRate = 0.0f;
        Owner.VGaugePlaceModel.SetGaugeRate(0.0f);
        Owner.VGaugePlaceModel.SetChargingRate(0.0f);
        m_kickback.Explode();
        Owner.AnimationPresenter.ResumeAirborneAnimation(PlayerJumpAnimationType.MOVING);
        m_kickback.BeginSlowMotion();
        m_kickback.Launch(Owner.Motor, m_settings);
    }

    /// <summary>実時間で待機時間とチャージを更新します。</summary>
    protected override void OnUpdate(float deltaTime)
    {
        if (m_isFinishing || m_kickback == null) return;
        float elapsed = Time.unscaledDeltaTime;
        m_elapsedTime += elapsed;

        if (Owner.InputReader.IsVBoostHeld)
        {
            m_hasStartedCharge = true;
            float chargePerSecond = Owner.BoostChargingParameterAsset
                .GetChargeAmountPerSecond(true) * m_settings.RechargeMultiplier;
            Owner.VGaugePlaceModel.AddChargingAmount(chargePerSecond * elapsed);
            Owner.VGaugePlaceModel.SetGaugeRate(Owner.VGaugePlaceModel.ChargingRate);
        }
        else if (m_hasStartedCharge)
        {
            Finish(true);
            return;
        }

        if ((!m_hasStartedCharge && m_elapsedTime >= m_kickback.NoChargeTimeout) ||
            m_elapsedTime >= m_settings.SlowMotionDuration)
            Finish(false);
    }

    /// <summary>自然に接地した場合もスローモーションを終了します。</summary>
    protected override void OnFixedUpdate()
    {
        if (!m_isFinishing && m_kickback != null &&
            m_elapsedTime > m_kickback.Parameters.NaturalLandingDelay && Owner.Monitor.IsGrounded)
            Finish(false);
    }

    /// <summary>着地、時間復帰、必要に応じたダッシュを要求します。</summary>
    private void Finish(bool requestedDash)
    {
        m_isFinishing = true;
        bool landed = m_kickback.TryLand(Owner.Monitor.GroundLayerMask);
        float chargeRate = Owner.VGaugePlaceModel.ChargingRate;
        bool isGrounded = landed || Owner.Monitor.IsGrounded;
        bool canDash = requestedDash && isGrounded && chargeRate > 0.0f;
        m_kickback.EndSlowMotion();

        if (canDash)
        {
            Vector3 direction = Owner.PlayerCamera != null
                ? Owner.PlayerCamera.LookDirection : Owner.transform.forward;
            Owner.BoostDashDirection = direction;
            Owner.CarriedBoostGaugeRate = chargeRate;
            Owner.SuspendedBoostGaugeRate = chargeRate;
            Machine.ChangeState<PlayerBoostDashingState>();
        }
        else
        {
            Owner.VGaugePlaceModel.SetGaugeRate(0.0f);
            if (isGrounded)
                Machine.ChangeState<PlayerIdlingState>();
            else
                Machine.ChangeState<PlayerJumpAirborneState>();
        }
    }

    /// <summary>中断時も時間倍率とチャージ状態を復帰します。</summary>
    protected override void OnExitState()
    {
        m_kickback?.EndSlowMotion();
        Owner.VGaugePlaceModel.EndCharging();
        Owner.Motor.StopImmediately();
    }
}
