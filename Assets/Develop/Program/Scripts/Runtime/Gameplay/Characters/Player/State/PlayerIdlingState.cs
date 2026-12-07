using UnityEngine;

/// <summary>
/// プレイヤーの待機状態を管理します。
/// </summary>
public sealed class PlayerIdlingState
    : StateBase<PlayerStateMachineComponent>
{
    // 通常移動パラメータ
    private PlayerMoveParameters m_moveParameters;

    // 移動中に開始されたため、停止チャージへ使用できない押下番号
    private int m_blockedStationaryChargePressId = -1;

    /// <summary>
    /// 待機開始時に呼ばれます。
    /// </summary>
    protected override void OnStartState()
    {
        m_moveParameters =
            Owner.MovementParameterAsset.CreateMoveParameters();

        // PlayerJumpingStateは下降開始時にIdlingStateへ遷移するため、
        // Idle開始時点ではまだ空中の場合があります。
        // ここではWALKING音を停止せず、着地して移動入力が無い時だけ停止します。
    }

    /// <summary>
    /// 一定間隔の更新処理を行います。
    /// </summary>
    protected override void OnFixedUpdate()
    {
        if (!Owner.Monitor.IsGrounded)
        {
            Machine.ChangeState<PlayerJumpAirborneState>();
            return;
        }

        // ダッシュ後に移動入力を離しても、残量があればチャージ攻撃を開始する。
        if (Owner.IsBoostSuspended &&
            Owner.SuspendedBoostGaugeRate > 0.0f &&
            Owner.Monitor.IsGrounded &&
            Owner.InputReader.IsAttackHeld &&
            PlayerContinuousAttack.CanReachFirstHitTick(Owner, false) &&
            Owner.InputReader.ConsumeAttackInput())
        {
            Machine.ChangeState<PlayerChargeAttackingState>();
            return;
        }

        //if (Owner.InputReader.ConsumeAttackInput() && Owner.Monitor.IsGrounded)
        //{
        //    Machine.ChangeState<PlayerAttackingState>();
        //    return;
        //}

        if (Owner.Monitor.CanStartJump &&
            Owner.InputReader.HasJumpInput)
        {
            Machine.ChangeState<PlayerJumpingState>();
            return;
        }

        if (Owner.GrindController.CanStartGrind(
            Owner.Monitor.IsRailed ? Owner.Monitor.HitRailInfo : null))
        {
            Machine.ChangeState<PlayerGrindingState>();
            return;
        }

        // 移動入力があれば移動状態へ遷移
        if (Owner.InputReader.HasMoveInput)
        {
            // Vブーストが中断中であれば、接地状態に関わらず
            // 通常歩行ではなくVブースト状態へ復帰する
            // （これはジャンプ等で中断したものの再開であり、
            // 　新規開始ではないため接地条件の対象外とする）
            if (Owner.IsBoostSuspended)
            {
                Machine.ChangeState<PlayerVRunningState>();
                return;
            }

            // 移動入力がある場合はWalkingStateでチャージ条件を判定する。
            // 正面入力だけでチャージ状態へ直接遷移しない。
            Machine.ChangeState<PlayerWalkingState>();
            return;
        }


        // 減速中に押されたチャージ入力は消費せず、後から左右入力された場合に
        // WalkingStateの移動チャージ条件で使用できるよう保持する。
        if (Owner.InputReader.HasVBoostStarted &&
            !Owner.Motor.IsHorizontallyStopped)
        {
            m_blockedStationaryChargePressId =
                Owner.InputReader.VBoostPressId;
        }

        bool wasPressedWhileMoving =
            m_blockedStationaryChargePressId ==
            Owner.InputReader.VBoostPressId;

        // 停止チャージは、完全停止してから新しく押された入力だけを使用する。
        // 移動中に押したまま無入力で停止しても、停止チャージへは流用しない。
        if (Owner.Monitor.IsGrounded &&
            Owner.Motor.IsHorizontallyStopped &&
            !wasPressedWhileMoving &&
            Owner.InputReader.ConsumeVBoostStarted())
        {
            Machine.ChangeState<PlayerStaticChargeState>();
            return;
        }

        // JumpingStateから引き継いだWALKING音は、
        // 空中では維持し、着地して移動入力が無い時だけ停止します。
        if (Owner.Monitor.IsGrounded &&
            !Owner.InputReader.HasMoveInput)
        {
            PlayerAudioActionUtility.StopSequential(
                Owner,
                PlayerAudioActionID.WALKING);
        }

        // 通常移動パラメータで停止
        Owner.Motor.Decelerate(
            m_moveParameters,
            Time.fixedDeltaTime);
    }
}
