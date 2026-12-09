using UnityEngine;

/// <summary>
/// 接地中の連続攻撃を管理します。
/// 攻撃の継続判定、エフェクト再生、通常状態への遷移を担当します。
/// </summary>
public abstract class PlayerGroundAttackingState
    : StateBase<PlayerStateMachineComponent>
{
    // 連続攻撃の制御
    private PlayerGroundAttack m_attack;

    // 状態遷移要求済みか
    private bool m_isTransitionPending;

    // 攻撃ヒット時のエフェクト
    private EffectHandle m_hitEffectHandle;
    private bool m_hasDamagedTarget;

    // 今回の攻撃で使用する音声ActionID
    private PlayerAudioActionID m_attackAudioActionID =
        PlayerAudioActionID.NONE;

    // Player固有のコントローラ振動制御
    private PlayerRumbleController m_rumbleController;

    /// <summary>攻撃種別に対応する処理を生成します。</summary>
    protected abstract PlayerGroundAttack CreateAttackPresentation();

    /// <summary>状態を初期化し、攻撃可能なら演出と判定を開始します。</summary>
    protected override void OnStartState()
    {
        m_isTransitionPending = false;
        m_attack = null;
        m_hitEffectHandle = default;
        m_hasDamagedTarget = false;

        m_rumbleController =
            Owner.GetComponent<PlayerRumbleController>();

        // 攻撃開始時点で種類を確定します。
        m_attack = CreateAttackPresentation();

        Owner.InputReader.DiscardVBoostPendingInput();
        Owner.InputReader.DiscardJumpPendingInput();

        Owner.AnimationPresenter
            .StopChargeAttackingAnimation();
        Owner.AnimationPresenter
            .StopAttackAnimation();

        // 初回ヒット判定前に速度切れになる攻撃は開始しません。
        if (!Owner.Monitor.IsGrounded ||
            !PlayerContinuousAttack.CanReachFirstHitTick(Owner, false))
        {
            m_attack = null;
            return;
        }

        // 音声のフォールバックが起きても、振動は元の攻撃種別を使います。
        bool isBoostAttack =
            m_attack.AudioActionID ==
            PlayerAudioActionID.ATTACKING_BOOST;

        m_attackAudioActionID =
            m_attack.AudioActionID;

        StartAttackAudio();

        Owner.AttackController.ContinuousAttackHit +=
            HandleContinuousAttackHit;
        m_attack.StartAttack(Owner);

        m_rumbleController?.StartAttackRumble(
            isBoostAttack);
    }

    /// <summary>攻撃入力が解除されたら攻撃を終了します。</summary>
    /// <param name="deltaTime">経過時間。</param>
    protected override void OnUpdate(float deltaTime)
    {
        if (m_isTransitionPending)
        {
            return;
        }

        if (m_attack == null ||
            !Owner.InputReader.IsAttackHeld)
        {
            FinishAttack();
        }
    }

    /// <summary>攻撃、状態遷移、命中演出を更新します。</summary>
    protected override void OnFixedUpdate()
    {
        if (m_isTransitionPending)
        {
            return;
        }

        Owner.InputReader.ConsumeAttackInput();

        if (TryTransitionToKickback())
        {
            return;
        }

        if (!CanContinueAttack())
        {
            FinishAttack();
            return;
        }

        if (TryTransitionToJump())
        {
            return;
        }

        UpdateHitEffect();
    }

    /// <summary>被弾などによる中断時も攻撃を終了します。</summary>
    protected override void OnExitState()
    {
        StopAttack();
    }

    /// <summary>
    /// 移動系の継続音から攻撃音へクロスフェードします。
    /// すでに攻撃音が開始済みの場合は再生成しません。
    /// </summary>
    private void StartAttackAudio()
    {
        if (PlayerAudioActionUtility.IsSequentialPlaying(
                Owner,
                m_attackAudioActionID))
        {
            return;
        }

        if (m_attackAudioActionID ==
                PlayerAudioActionID.ATTACKING_BOOST &&
            PlayerAudioActionUtility.IsSequentialPlaying(
                Owner,
                PlayerAudioActionID.ATTACKING_NORMAL))
        {
            m_attackAudioActionID =
                PlayerAudioActionID.ATTACKING_NORMAL;
            return;
        }

        if (TryCrossFadeAttackFrom(
                PlayerAudioActionID.WALKING))
        {
            return;
        }

        if (TryCrossFadeAttackFrom(
                PlayerAudioActionID.V_RUNNING))
        {
            return;
        }

        bool hasPlayed =
            PlayerAudioActionUtility.PlaySequential(
                Owner,
                m_attackAudioActionID);

        if (hasPlayed ||
            m_attackAudioActionID !=
                PlayerAudioActionID.ATTACKING_BOOST)
        {
            return;
        }

        m_attackAudioActionID =
            PlayerAudioActionID.ATTACKING_NORMAL;

        PlayerAudioActionUtility.PlaySequential(
            Owner,
            m_attackAudioActionID);
    }

    /// <summary>指定した継続音から攻撃音への切り替えを試みます。</summary>
    /// <param name="sourceActionID">遷移元の音声ActionID。</param>
    /// <returns>true：切り替えた。false：切り替えられなかった。</returns>
    private bool TryCrossFadeAttackFrom(
        PlayerAudioActionID sourceActionID)
    {
        if (!PlayerAudioActionUtility.IsSequentialPlaying(
                Owner,
                sourceActionID))
        {
            return false;
        }

        if (PlayerAudioActionUtility.CrossFadeSequential(
                Owner,
                sourceActionID,
                m_attackAudioActionID))
        {
            return true;
        }

        // ブースト攻撃音が未登録なら通常攻撃音へ切り替えます。
        if (m_attackAudioActionID ==
                PlayerAudioActionID.ATTACKING_BOOST &&
            PlayerAudioActionUtility.CrossFadeSequential(
                Owner,
                sourceActionID,
                PlayerAudioActionID.ATTACKING_NORMAL))
        {
            m_attackAudioActionID =
                PlayerAudioActionID.ATTACKING_NORMAL;
            return true;
        }

        PlayerAudioActionUtility.StopSequential(
            Owner,
            sourceActionID,
            true);

        return false;
    }

    /// <summary>地上攻撃を継続できるか確認します。</summary>
    /// <returns>true：継続できる。false：攻撃を終了する。</returns>
    private bool CanContinueAttack()
    {
        if (m_attack == null ||
            !Owner.Monitor.IsGrounded)
        {
            return false;
        }

        // 一度ダメージが通らなかっただけでは終了させません。
        return m_attack.UpdateAttack(
            Time.fixedDeltaTime);
    }

    /// <summary>攻撃判定、演出、振動、音声を停止します。</summary>
    private void StopAttack()
    {
        Owner.AttackController.ContinuousAttackHit -=
            HandleContinuousAttackHit;

        StopHitEffect();
        m_rumbleController?.StopAttackRumble();

        Owner.AnimationPresenter
            .StopChargeAttackingAnimation();
        Owner.AnimationPresenter
            .StopAttackAnimation();

        m_attack?.StopAttack();
        m_attack = null;

        if (m_attackAudioActionID !=
            PlayerAudioActionID.NONE)
        {
            PlayerAudioActionUtility.StopSequential(
                Owner,
                m_attackAudioActionID);

            m_attackAudioActionID =
                PlayerAudioActionID.NONE;
        }

        Owner.InputReader
            .DiscardVBoostPendingInput();
    }

    /// <summary>
    /// ダメージが通った対象との接触中だけ、
    /// ヒット振動と命中エフェクトを有効にします。
    /// </summary>
    private void UpdateHitEffect()
    {
        if (m_attack == null)
        {
            return;
        }

        bool hasDamagingContact =
            m_hasDamagedTarget &&
            Owner.AttackController.IsHittingAnyTarget();

        // 接触しただけでダメージが通らない場合は、
        // ヒット振動へ切り替えません。
        m_rumbleController?.SetAttackHitState(
            hasDamagingContact);

        if (!hasDamagingContact ||
            m_hitEffectHandle.IsValid)
        {
            return;
        }

        EffectId effectId =
            GetHitEffectId();

        if (effectId == EffectId.NONE)
        {
            return;
        }

        m_hitEffectHandle =
            Owner.EffectEmitter.PlayAttached(
                effectId);
    }

    /// <summary>実際にダメージが通った命中を記録します。</summary>
    /// <param name="target">ダメージを受けた対象。</param>
    private void HandleContinuousAttackHit(
        IDamageable target)
    {
        m_hasDamagedTarget = true;
    }

    /// <summary>攻撃開始時に確定した種類の命中エフェクトを取得します。</summary>
    /// <returns>再生するエフェクトID。</returns>
    private EffectId GetHitEffectId()
    {
        return m_attack.HitEffectId;
    }

    /// <summary>命中エフェクトを停止します。</summary>
    private void StopHitEffect()
    {
        m_hitEffectHandle.Stop(
            EffectStopMode.GRACEFUL);

        m_hitEffectHandle = default;
    }

    /// <summary>ジャンプへの遷移を試みます。</summary>
    /// <returns>true：遷移した。false：遷移しなかった。</returns>
    private bool TryTransitionToJump()
    {
        if (!Owner.Monitor.CanStartJump ||
            !Owner.InputReader.HasJumpInput)
        {
            return false;
        }

        m_isTransitionPending = true;

        StopAttack();

        Machine.ChangeState<
            PlayerJumpingState>();

        return true;
    }

    /// <summary>後方入力とジャンプ押下からキックバックへの遷移を試みます。</summary>
    /// <returns>true：遷移を要求した。false：条件を満たさない。</returns>
    private bool TryTransitionToKickback()
    {
        // 後方入力がないフレームの押下履歴も消費し、後からの誤発動を防ぎます。
        bool hasJumpPress = Owner.InputReader.ConsumeJumpPress();
        PlayerKickbackController kickback = Owner.GetComponent<PlayerKickbackController>();
        if (m_attack == null || kickback == null || !kickback.IsConfigured ||
            Owner.InputReader.MoveInput.y > -kickback.BackwardInputThreshold ||
            Owner.VGaugePlaceModel.GaugeRate < kickback.RequiredGaugeRate ||
            !hasJumpPress)
            return false;

        m_isTransitionPending = true;
        StopAttack();
        Machine.ChangeState<PlayerKickbackState>();
        return true;
    }

    /// <summary>攻撃を終了して待機状態へ遷移します。</summary>
    private void FinishAttack()
    {
        if (m_isTransitionPending)
        {
            return;
        }

        m_isTransitionPending = true;

        StopAttack();

        Machine.ChangeState<
            PlayerIdlingState>();
    }
}
