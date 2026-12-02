using UnityEngine;

/// <summary>ブーストダッシュと通常ブースト移動に共通する入力と演出を管理します。</summary>
public abstract class PlayerBoostRunningStateBase : StateBase<PlayerStateMachineComponent>
{
    private const float MIN_BOOST_DURATION = 0.01f;

    private EffectHandle m_loopEffect;
    private bool m_isHandingOff;

    // State終了時の音声停止を、
    // シーケンス間クロスフェード側で処理しているか
    private bool m_isAudioTransitionHandled;

    // 完全停止としてVブーストENDを
    // 再生する必要があるか
    private bool m_shouldPlayBoostEndAudio;

    /// <summary>通常ブースト移動中に入力がなくなった場合だけ停止します。</summary>
    protected abstract bool StopsWithoutMoveInput { get; }

    /// <summary>状態ごとのブースト移動を更新します。</summary>
    protected abstract void UpdateBoostMovement();

    /// <summary>ブーストゲージの消費と共通演出を開始します。</summary>
    /// <param name="isHandoff">ダッシュからの引き継ぎならtrue。</param>
    /// <param name="loopEffect">引き継ぐ継続エフェクト。</param>
    protected void StartBoost(
        bool isHandoff = false,
        EffectHandle loopEffect = default,
        bool resumeAudioFromLoop = false)
    {
        m_isHandingOff = false;
        m_isAudioTransitionHandled = false;
        m_shouldPlayBoostEndAudio = false;

        float duration = Mathf.Max(
            Owner.VBoostMovementParameterAsset.StableBoostDuration,
            MIN_BOOST_DURATION);
        Owner.SetBoostGaugeDepletionRate(1.0f / duration);

        if (isHandoff)
        {
            m_loopEffect = loopEffect;
            return;
        }

        PlayerAudioActionUtility.StopSequential(
            Owner,
            PlayerAudioActionID.WALKING,
            true);

        if (resumeAudioFromLoop)
        {
            PlayerAudioActionUtility.PlaySequentialFromLoop(
                Owner,
                PlayerAudioActionID.V_RUNNING);
        }
        else
        {
            PlayerAudioActionUtility.PlaySequential(
                Owner,
                PlayerAudioActionID.V_RUNNING);
        }
        Owner.AnimationPresenter.PlayVBoostRunningAnimation();
        Owner.VGaugePlaceModel.SetGaugeRate(Owner.SuspendedBoostGaugeRate);
        Owner.EffectEmitter.Play(EffectId.PLAYER_MOVE_VBOOST_I);
        m_loopEffect = Owner.EffectEmitter.Play(EffectId.PLAYER_MOVE_VBOOST_L);
    }

    /// <summary>
    /// Vブースト音から別の継続音へクロスフェードします。
    /// 成功した場合、State終了時のV_RUNNING停止はController側へ任せます。
    /// </summary>
    /// <param name="toActionID">遷移先ActionID。</param>
    /// <param name="startFromLoop">
    /// true：遷移先のSTARTを飛ばしてLOOPから開始します。
    /// false：遷移先のSTARTから開始します。
    /// </param>
    /// <returns>
    /// true：クロスフェードを開始しました。
    /// false：開始できませんでした。
    /// </returns>
    protected bool TryCrossFadeBoostAudioTo(
        PlayerAudioActionID toActionID,
        bool startFromLoop = false)
    {
        bool hasStarted =
            startFromLoop
                ? PlayerAudioActionUtility
                    .CrossFadeSequentialToLoop(
                        Owner,
                        PlayerAudioActionID.V_RUNNING,
                        toActionID)
                : PlayerAudioActionUtility
                    .CrossFadeSequential(
                        Owner,
                        PlayerAudioActionID.V_RUNNING,
                        toActionID);

        if (hasStarted)
        {
            m_isAudioTransitionHandled = true;
        }

        return hasStarted;
    }

    /// <summary>ダッシュ演出を維持したまま通常ブースト移動へ渡します。</summary>
    protected void HandOffToStableBoost()
    {
        m_isHandingOff = true;
        Machine.ChangeState<PlayerVRunningState>(m_loopEffect);
    }

    /// <summary>攻撃、ゲージ切れ、ジャンプ、レール移動を判定してから移動します。</summary>
    protected override void OnFixedUpdate()
    {
        if (m_isHandingOff) return;

        // 接地前の押下を消費せず、ダッシュ終端の一時的な非接地を跨いで保持する。
        if (Owner.Monitor.IsGrounded &&
            Owner.InputReader.IsAttackHeld &&
            Owner.InputReader.ConsumeAttackInput())
        {
            SuspendBoost();

            bool isBoostAttack =
                Owner.IsBoostSuspended &&
                Owner.SuspendedBoostGaugeRate > 0.0f;

            PlayerAudioActionID attackActionID =
                PlayerAudioActionUtility.GetAttackActionID(
                    isBoostAttack);

            bool hasCrossFaded =
                TryCrossFadeBoostAudioTo(
                    attackActionID);

            // ブースト攻撃音が未登録の場合は、
            // 通常攻撃音へクロスフェードしてフォールバックします。
            if (!hasCrossFaded &&
                attackActionID ==
                    PlayerAudioActionID.ATTACKING_BOOST)
            {
                hasCrossFaded =
                    TryCrossFadeBoostAudioTo(
                        PlayerAudioActionID.ATTACKING_NORMAL);
            }

            if (!hasCrossFaded)
            {
                PlayerAudioActionUtility.StopSequential(
                    Owner,
                    PlayerAudioActionID.V_RUNNING,
                    true);
            }

            if (isBoostAttack)
            {
                Machine.ChangeState<
                    PlayerChargeAttackingState>();
            }
            else
            {
                Machine.ChangeState<
                    PlayerAttackingState>();
            }

            return;
        }

        if (Owner.SuspendedBoostGaugeRate <= 0.0f)
        {
            Owner.InputReader.ConsumeVBoostInput();

            // 入力が無い場合は通常歩行を挟まず停止し、
            // VブーストENDを再生します。
            if (StopsWithoutMoveInput &&
                !Owner.InputReader.HasMoveInput)
            {
                m_shouldPlayBoostEndAudio =
                    true;

                Machine.ChangeState<
                    PlayerIdlingState>();

                return;
            }

            // 通常歩行へ移る場合はwalk_Inを再生せず、
            // boost_Loopからwalk_Loopへ直接クロスフェードします。
            Owner.VGaugePlaceModel.SetGaugeRate(
                0.0f);

            TryCrossFadeBoostAudioTo(
                PlayerAudioActionID.WALKING,
                true);

            Machine.ChangeState<
                PlayerWalkingState>();

            return;
        }

        if (StopsWithoutMoveInput && !Owner.InputReader.HasMoveInput)
        {
            SuspendBoost();
            Machine.ChangeState<PlayerIdlingState>();
            return;
        }

        if (Owner.Monitor.CanStartJump && Owner.InputReader.HasJumpInput)
        {
            SuspendBoost();
            Machine.ChangeState<PlayerJumpingState>();
            return;
        }

        if (Owner.GrindController.CanStartGrind(
            Owner.Monitor.IsRailed
                ? Owner.Monitor.HitRailInfo
                : null))
        {
            SuspendBoost();

            TryCrossFadeBoostAudioTo(
                PlayerAudioActionID.RAIL_GRINDING);

            Machine.ChangeState<PlayerGrindingState>(
                Owner.Monitor.HitRailInfo);

            return;
        }

        UpdateBoostMovement();
    }

    /// <summary>ブースト中断時に残量を保持します。</summary>
    private void SuspendBoost()
    {
        Owner.IsBoostSuspended = true;
    }

    /// <summary>ブースト演出を終了します。ダッシュからの引き継ぎ時は維持します。</summary>
    protected override void OnExitState()
    {
        if (m_isHandingOff) return;

        Owner.AnimationPresenter.StopVBoostRunningAnimation();
        m_loopEffect.Stop();
        Owner.EffectEmitter.Play(EffectId.PLAYER_MOVE_VBOOST_O);

        // 別の継続音へクロスフェード中の場合は、
        // Controller側がV_RUNNINGをフェードアウトして停止します。
        if (m_isAudioTransitionHandled)
        {
            return;
        }

        if (Owner.IsBoostSuspended ||
            m_shouldPlayBoostEndAudio)
        {
            PlayerAudioActionUtility.StopSequential(
                Owner,
                PlayerAudioActionID.V_RUNNING,
                false);

            return;
        }

        PlayerAudioActionUtility.StopSequential(
            Owner,
            PlayerAudioActionID.V_RUNNING,
            true);

        Owner.VGaugePlaceModel.SetGaugeRate(
            0.0f);
    }
}
