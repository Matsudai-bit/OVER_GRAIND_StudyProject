
using UnityEngine;

/// <summary>
/// プレイヤーの通常歩行状態を管理します。
/// </summary>
public sealed class PlayerWalkingState
    : StateBase<PlayerStateMachineComponent>
{
    // 通常移動用パラメータ
    private PlayerMoveParameters m_moveParameters;
    private Vector3 m_movingChargeStartDirection;
    private bool m_isWaitingForMovingCharge;

    // 現在、MOVE_BRAKEシーケンスをブレーキ音として使用中か
    private bool m_isBrakeAudioActive;

    // MOVE_BRAKEのEND完了後、
    // WALKING LOOPへ戻る遷移を待機中か
    private bool m_isBrakeAudioEnding;

    // State終了後もBrake ENDまたはWalking復帰を
    // 継続させる必要があるか
    private bool m_allowBrakeAudioAfterExit;

    /// <summary>
    /// 状態開始時に移動パラメータを取得し、
    /// 歩行アニメーションと歩行SEを開始します。
    /// </summary>
    protected override void OnStartState()
    {
        m_isWaitingForMovingCharge = false;
        m_isBrakeAudioActive = false;
        m_isBrakeAudioEnding = false;
        m_allowBrakeAudioAfterExit = false;

        m_moveParameters =
            Owner.MovementParameterAsset.CreateMoveParameters();

        Owner.AnimationPresenter.PlayWalkAnimation();

        // 歩行音を再生します。
        bool hasPlayed = PlayerAudioActionUtility.PlaySequential(
            Owner,
            PlayerAudioActionID.WALKING);

        if (!hasPlayed)
        {
            Debug.LogWarning(
                "[PlayerWalkingState] 歩行音の再生に失敗しました。");
        }
        else
        {
            Debug.Log(
                "[PlayerWalkingState] 歩行音の再生に成功しました。");
        }
    }

    /// <summary>
    /// 固定時間間隔で状態遷移の判定と移動処理を実行します。
    /// </summary>
    protected override void OnFixedUpdate()
    {
        if (!Owner.Monitor.IsGrounded)
        {
            Machine.ChangeState<PlayerJumpAirborneState>();
            return;
        }

        // 攻撃入力を確認します。
        if (Owner.Monitor.IsGrounded &&
            (Owner.Monitor.HorizontalSpeed >= 1.0f ||
             (Owner.IsBoostSuspended && Owner.SuspendedBoostGaugeRate > 0.0f)) &&
            PlayerContinuousAttack.CanReachFirstHitTick(Owner, false) &&
            Owner.InputReader.ConsumeAttackInput())
        {
            PrepareBrakeAudioForActionTransition();

            // 攻撃音へのクロスフェードは
            // PlayerGroundAttackingState側で開始します。
            if (Owner.IsBoostSuspended &&
                Owner.SuspendedBoostGaugeRate > 0.0f)
                Machine.ChangeState<PlayerChargeAttackingState>();
            else
                Machine.ChangeState<PlayerAttackingState>();
            return;
        }

        // ジャンプ入力を確認します。
        // 移動入力がなくてもジャンプできるようにします。
        if (Owner.Monitor.CanStartJump &&
            Owner.InputReader.HasJumpInput)
        {
            PrepareBrakeAudioForJumpTransition();

            Machine.ChangeState<PlayerJumpingState>();
            return;
        }

        // グラインド可能な場合はグラインド状態へ遷移します。
        if (Owner.GrindController.CanStartGrind(
            Owner.Monitor.IsRailed
                ? Owner.Monitor.HitRailInfo
                : null))
        {
            PrepareBrakeAudioForActionTransition();

            // 歩行音からレール音への切り替えは、
            // PlayerGrindingState開始時にクロスフェードします。
            Machine.ChangeState<PlayerGrindingState>(
                Owner.Monitor.HitRailInfo);

            // グラインドへの遷移後は通常移動処理を実行しません。
            return;
        }

        // 移動入力がなくなった場合は待機状態へ遷移します。
        if (!Owner.InputReader.HasMoveInput)
        {
            PrepareBrakeAudioForIdleTransition();

            // 待機状態への遷移時に歩行SEを停止します。
            // ジャンプ時はこの処理を通らないため、
            // ジャンプ中の歩行SEは継続します。
            PlayerAudioActionUtility.StopSequential(
                Owner,
                PlayerAudioActionID.WALKING);

            // Vブースト入力が残らないように消費します。
            Owner.InputReader.ConsumeVBoostInput();

            Machine.ChangeState<PlayerIdlingState>();
            return;
        }

        // 移動チャージの開始方向を更新します。
        UpdateMovingChargeStartDirection();

        // 接地中のみ新規の移動チャージを許可します。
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
            PrepareBrakeAudioForActionTransition();

            Machine.ChangeState<PlayerDynamicChargeState>();
            return;
        }

        // 通常移動を実行します。
        Owner.Motor.Move(
            Owner.InputReader.MoveInput,
            m_moveParameters,
            Time.fixedDeltaTime);

        UpdateBrakeAudio();
    }

    /// <summary>
    /// Motorのブレーキ状態に応じて
    /// WALKINGとMOVE_BRAKEのシーケンスを切り替えます。
    /// </summary>
    private void UpdateBrakeAudio()
    {
        if (m_isBrakeAudioEnding &&
            !PlayerAudioActionUtility.IsSequentialPlaying(
                Owner,
                PlayerAudioActionID.MOVE_BRAKE))
        {
            m_isBrakeAudioEnding = false;
        }

        if (Owner.Motor.IsBraking)
        {
            if (m_isBrakeAudioEnding)
            {
                PlayerAudioActionUtility
                    .CancelEndSequentialTransition(
                        Owner,
                        PlayerAudioActionID.MOVE_BRAKE,
                        true);

                m_isBrakeAudioEnding = false;
            }

            if (m_isBrakeAudioActive)
            {
                return;
            }

            bool hasStartedBrake =
                PlayerAudioActionUtility.CrossFadeSequential(
                    Owner,
                    PlayerAudioActionID.WALKING,
                    PlayerAudioActionID.MOVE_BRAKE);

            if (!hasStartedBrake)
            {
                hasStartedBrake =
                    PlayerAudioActionUtility.PlaySequential(
                        Owner,
                        PlayerAudioActionID.MOVE_BRAKE);
            }

            m_isBrakeAudioActive =
                hasStartedBrake;

            return;
        }

        if (!m_isBrakeAudioActive)
        {
            return;
        }

        bool hasStartedEndCrossFade =
            PlayerAudioActionUtility
                .CrossFadeSequentialEndToLoop(
                    Owner,
                    PlayerAudioActionID.MOVE_BRAKE,
                    PlayerAudioActionID.WALKING);

        if (!hasStartedEndCrossFade)
        {
            PlayerAudioActionUtility.StopSequential(
                Owner,
                PlayerAudioActionID.MOVE_BRAKE);

            PlayerAudioActionUtility.PlaySequentialFromLoop(
                Owner,
                PlayerAudioActionID.WALKING);
        }

        m_isBrakeAudioActive = false;
        m_isBrakeAudioEnding = false;
    }

    /// <summary>
    /// 攻撃・レール・移動チャージなど別の継続音へ移る前に、
    /// Brake音を即時停止してWalking LOOPを復元します。
    /// </summary>
    private void PrepareBrakeAudioForActionTransition()
    {
        if (!m_isBrakeAudioActive &&
            !m_isBrakeAudioEnding &&
            !PlayerAudioActionUtility.IsSequentialPlaying(
                Owner,
                PlayerAudioActionID.MOVE_BRAKE))
        {
            return;
        }

        PlayerAudioActionUtility.CancelEndSequentialTransition(
            Owner,
            PlayerAudioActionID.MOVE_BRAKE,
            true);

        PlayerAudioActionUtility.StopSequential(
            Owner,
            PlayerAudioActionID.MOVE_BRAKE,
            true);

        PlayerAudioActionUtility.PlaySequentialFromLoop(
            Owner,
            PlayerAudioActionID.WALKING);

        m_isBrakeAudioActive = false;
        m_isBrakeAudioEnding = false;
    }

    /// <summary>
    /// Jumpへ移る際、Brake ENDからWalking LOOPへクロスフェードします。
    /// </summary>
    private void PrepareBrakeAudioForJumpTransition()
    {
        if (m_isBrakeAudioEnding)
        {
            m_allowBrakeAudioAfterExit = true;
            return;
        }

        if (!m_isBrakeAudioActive)
        {
            return;
        }

        bool hasStartedEndCrossFade =
            PlayerAudioActionUtility
                .CrossFadeSequentialEndToLoop(
                    Owner,
                    PlayerAudioActionID.MOVE_BRAKE,
                    PlayerAudioActionID.WALKING);

        if (hasStartedEndCrossFade)
        {
            m_isBrakeAudioActive = false;
            m_isBrakeAudioEnding = false;
            m_allowBrakeAudioAfterExit = true;
            return;
        }

        PrepareBrakeAudioForActionTransition();
    }

    /// <summary>
    /// Idleへ移る際はBrake ENDのみを残し、
    /// Walking LOOPへの復帰予約を解除します。
    /// </summary>
    private void PrepareBrakeAudioForIdleTransition()
    {
        if (m_isBrakeAudioEnding)
        {
            PlayerAudioActionUtility.CancelEndSequentialTransition(
                Owner,
                PlayerAudioActionID.MOVE_BRAKE,
                false);

            m_isBrakeAudioEnding = false;
            m_allowBrakeAudioAfterExit = true;
            return;
        }

        if (!m_isBrakeAudioActive)
        {
            return;
        }

        PlayerAudioActionUtility.StopSequential(
            Owner,
            PlayerAudioActionID.MOVE_BRAKE);

        m_isBrakeAudioActive = false;
        m_allowBrakeAudioAfterExit = true;
    }

    /// <summary>
    /// チャージボタン押下時の移動方向を保持し、
    /// 移動チャージの開始判定に使用します。
    /// </summary>
    private void UpdateMovingChargeStartDirection()
    {
        if (!Owner.InputReader.IsVBoostHeld)
        {
            m_isWaitingForMovingCharge = false;
            return;
        }

        if (m_isWaitingForMovingCharge ||
            !Owner.InputReader.ConsumeVBoostStarted())
        {
            return;
        }

        m_movingChargeStartDirection =
            Owner.Motor.HorizontalDirection;

        m_isWaitingForMovingCharge = true;
    }

    /// <summary>
    /// 状態終了時に歩行アニメーションを停止します。
    /// </summary>
    protected override void OnExitState()
    {
        if (!m_allowBrakeAudioAfterExit)
        {
            PlayerAudioActionUtility.CancelEndSequentialTransition(
                Owner,
                PlayerAudioActionID.MOVE_BRAKE,
                true);

            PlayerAudioActionUtility.StopSequential(
                Owner,
                PlayerAudioActionID.MOVE_BRAKE,
                true);
        }

        // 歩行SEはここでは停止しません。
        // ・JumpingStateでは歩行SEを継続します。
        // ・IdlingStateへの遷移前に停止します。
        // ・AttackingStateへの遷移前に停止します。
        // ・GrindingStateへの遷移前に停止します。
        // ・BoostChargingStateへの遷移時は遷移先で管理します。
        Owner.AnimationPresenter.StopWalkAnimation();
    }
}
