using UnityEngine;

/// <summary>爆発離脱、スローモーション中の再チャージ、着地後のダッシュを制御します。</summary>
public sealed class PlayerKickbackState : StateBase<PlayerStateMachineComponent>
{
    private readonly SplineRailInfo m_returnRail;
    private readonly int m_railDirection;
    private readonly float m_railSpeed;
    private PlayerKickbackController m_kickback;
    private PlayerKickbackParameterAsset.RankSettings m_settings;
    private float m_elapsedTime;
    private float m_chargeElapsedTime;
    private bool m_hasStartedCharge;
    private bool m_hasLeftGround;
    private bool m_hasStoppedRetreat;
    private bool m_hasStartedDescent;
    private bool m_isLandingRequested;
    private bool m_isDashRequested;
    private bool m_isFinishing;
    private bool m_isCutsceneLandingRequested;

    /// <summary>通常攻撃からのキックバックを開始します。</summary>
    public PlayerKickbackState() { }

    /// <summary>レールジャンプ攻撃からのキックバックに復帰先を渡します。</summary>
    /// <param name="returnRail">ジャンプ元のレール。</param>
    /// <param name="railDirection">元の滑走方向。</param>
    /// <param name="railSpeed">元の滑走速度。</param>
    public PlayerKickbackState(SplineRailInfo returnRail, int railDirection, float railSpeed)
    {
        m_returnRail = returnRail;
        m_railDirection = railDirection;
        m_railSpeed = railSpeed;
    }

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
        m_kickback.SequenceChangedEvent?.RegisterListener(HandleSequenceChanged);
        Owner.GetComponent<PlayerTargetingController>()?.CancelTargetingForKickback();
        Owner.InputReader.SuppressJumpUntilRelease();
        Owner.InputReader.DiscardVBoostPendingInput();
        Owner.IsBoostSuspended = false;
        Owner.SetBoostGaugeDepletionRate(0.0f);
        Owner.CarriedBoostGaugeRate = 0.0f;
        Owner.SuspendedBoostGaugeRate = 0.0f;
        Owner.VGaugePlaceModel.SetGaugeRate(0.0f);
        Owner.VGaugePlaceModel.SetChargingRate(0.0f);
        m_kickback.Explode();
        // 爆発で膝の弱点が壊れ、同じ呼び出し中にカットシーンが始まる場合があります。
        if (m_isCutsceneLandingRequested) return;
        Owner.AnimationPresenter.ResumeAirborneAnimation(PlayerJumpAnimationType.MOVING);
        m_kickback.BeginSlowMotion();
        m_kickback.Launch(Owner.Motor, m_settings);
    }

    /// <summary>実時間で待機時間とチャージを更新します。</summary>
    protected override void OnUpdate(float deltaTime)
    {
        if (m_isFinishing || m_kickback == null) return;
        if (m_isCutsceneLandingRequested)
        {
            CompleteLanding(false);
            return;
        }
        float elapsed = Time.unscaledDeltaTime;
        m_elapsedTime += elapsed;

        if (m_isLandingRequested)
        {
            TryCompleteRequestedLanding();
            return;
        }

        if (!m_hasStoppedRetreat && m_elapsedTime >= m_settings.SlowMotionDuration)
        {
            m_hasStoppedRetreat = true;
            m_kickback.StopRetreatHorizontal();
        }

        if (Owner.InputReader.IsVBoostHeld)
        {
            m_hasStartedCharge = true;
            m_chargeElapsedTime += elapsed;
            float chargePerSecond = Owner.BoostChargingParameterAsset
                .GetChargeAmountPerSecond(true) * m_settings.RechargeMultiplier;
            Owner.VGaugePlaceModel.AddChargingAmount(chargePerSecond * elapsed);
            Owner.VGaugePlaceModel.SetGaugeRate(Owner.VGaugePlaceModel.ChargingRate);
        }
        else if (m_hasStartedCharge)
        {
            RequestLanding(true);
            return;
        }

        if (!m_hasStartedDescent &&
            ((!m_hasStartedCharge && m_elapsedTime >= m_kickback.NoChargeTimeout) ||
             (m_hasStartedCharge && m_chargeElapsedTime >= m_settings.SlowMotionDuration)))
        {
            // 時間切れでは着地させず、離脱移動を止めて自然落下を開始します。
            m_hasStartedDescent = true;
            m_kickback.BeginDescent();
        }
    }

    /// <summary>離脱後に下降して再接地した場合だけ着地を確定します。</summary>
    protected override void OnFixedUpdate()
    {
        if (m_isFinishing || m_isCutsceneLandingRequested || m_kickback == null) return;

        if (Owner.InputReader.HasMoveInput)
        {
            Vector3 facingDirection = Owner.Motor.CalculateCameraRelativeDirection(
                Owner.InputReader.MoveInput);
            m_kickback.TurnFacingInAir(facingDirection);
        }

        if (m_kickback.CanLandOnRail(m_returnRail))
        {
            if (m_elapsedTime >= m_kickback.Parameters.NaturalLandingDelay &&
                m_kickback.TryLandOnRail(m_returnRail, Owner.GrindController.RideHeight,
                    false, out float positionT))
                CompleteRailLanding(positionT, m_isDashRequested || m_hasStartedCharge);
            return;
        }

        // 発動直後は足元の接地判定球がまだ地面に重なるため、
        // 一度空中に出たことを確認してから着地判定を有効にします。
        if (!Owner.Monitor.IsGrounded)
        {
            m_hasLeftGround = true;
            return;
        }

        if ((m_hasLeftGround || m_hasStartedDescent) &&
            m_elapsedTime >= m_kickback.Parameters.NaturalLandingDelay &&
            Owner.Monitor.HasGroundContact &&
            Owner.Motor.VerticalVelocity <= 0.0f)
        {
            // LTを離す前に自然着地しても、空中で蓄積したチャージをダッシュへ渡します。
            CompleteLanding(m_isDashRequested || m_hasStartedCharge);
        }
    }

    /// <summary>LT解除による即時着地を要求します。</summary>
    private void RequestLanding(bool requestedDash)
    {
        m_isLandingRequested = true;
        m_isDashRequested = requestedDash;
        TryCompleteRequestedLanding();
    }

    /// <summary>地面を検出できた時だけ着地を完了します。</summary>
    private void TryCompleteRequestedLanding()
    {
        if (m_kickback.CanLandOnRail(m_returnRail))
        {
            if (m_kickback.TryLandOnRail(m_returnRail, Owner.GrindController.RideHeight,
                    true, out float positionT))
                CompleteRailLanding(positionT, m_isDashRequested);
            return;
        }

        if (m_kickback.TryLand(Owner.Monitor.GroundLayerMask))
            CompleteLanding(m_isDashRequested);
    }

    /// <summary>チャージ量と元の滑走速度を引き継ぎ、レール上のグラインドを再開します。</summary>
    /// <param name="positionT">着地したレール位置。</param>
    /// <param name="requestedDash">チャージをレール上の加速に使う場合はtrue。</param>
    private void CompleteRailLanding(float positionT, bool requestedDash)
    {
        if (m_isFinishing) return;
        m_isFinishing = true;

        float chargeRate = Owner.VGaugePlaceModel.ChargingRate;
        float boostRate = requestedDash && chargeRate > 0.0f ? chargeRate : 0.0f;
        m_kickback.EndSlowMotion();
        Owner.InputReader.SuppressRailChargeUntilRelease();
        Owner.CarriedBoostGaugeRate = boostRate;
        Owner.SuspendedBoostGaugeRate = boostRate;
        Owner.IsBoostSuspended = boostRate > 0.0f;
        Owner.VGaugePlaceModel.SetGaugeRate(boostRate);
        Machine.ChangeState<PlayerGrindingState>(
            m_returnRail, positionT, m_railDirection, m_railSpeed, boostRate);
    }

    /// <summary>着地後に時間倍率を戻し、必要に応じてダッシュを開始します。</summary>
    private void CompleteLanding(bool requestedDash)
    {
        if (m_isFinishing) return;
        m_isFinishing = true;
        float chargeRate = Owner.VGaugePlaceModel.ChargingRate;
        bool canDash = requestedDash && chargeRate > 0.0f;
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
            Machine.ChangeState<PlayerIdlingState>();
        }
    }

    /// <summary>カットシーン開始時にキックバックを中断し、即時着地と通常速度への復帰を行います。</summary>
    /// <param name="eventData">開始したシーケンスの情報。</param>
    private void HandleSequenceChanged(GameplaySequenceChangedEventData eventData)
    {
        if (m_isFinishing || m_isCutsceneLandingRequested ||
            eventData.EventType != GameplaySequenceEventType.STARTED ||
            eventData.Sequence == null ||
            eventData.Sequence.RequiredMode != GameplayModeType.CINEMATIC)
            return;

        m_isCutsceneLandingRequested = true;
        m_kickback.EndSlowMotion();
        if (!m_kickback.TryLand(Owner.Monitor.GroundLayerMask, true))
            Debug.LogWarning("カットシーン開始時の着地先が見つかりません。地面レイヤーを確認してください。", Owner);
        Owner.Motor.StopImmediately();
    }

    /// <summary>中断時も時間倍率とチャージ状態を復帰します。</summary>
    protected override void OnExitState()
    {
        m_kickback?.SequenceChangedEvent?.UnregisterListener(HandleSequenceChanged);
        m_kickback?.EndSlowMotion();
        Owner.VGaugePlaceModel.EndCharging();
        Owner.Motor.StopImmediately();
    }
}
