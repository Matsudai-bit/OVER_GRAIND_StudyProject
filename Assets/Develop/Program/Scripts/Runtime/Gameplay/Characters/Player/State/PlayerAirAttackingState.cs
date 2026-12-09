/// <summary>レール移動状態内の空中攻撃を管理するサブ状態です。</summary>
public sealed class PlayerAirAttackingState
{
    private readonly PlayerStateMachineComponent m_owner;
    private readonly PlayerRumbleController m_rumbleController;

    private PlayerAirAttack m_attack;
    private bool m_isBoostAttack;
    private PlayerAudioActionID m_audioActionID =
        PlayerAudioActionID.NONE;

    /// <summary>空中攻撃中か取得します。</summary>
    public bool IsActive => m_attack != null;
    /// <summary>現在の空中攻撃がブースト攻撃か取得します。</summary>
    public bool IsBoostAttack => IsActive && m_isBoostAttack;

    /// <summary>命中時の滞空処理が有効か取得します。</summary>
    public bool IsAirHitStopping => m_attack != null && m_attack.IsAirHitStopping;

    /// <summary>サブ状態を生成します。</summary>
    /// <param name="owner">攻撃するプレイヤー。</param>
    public PlayerAirAttackingState(
        PlayerStateMachineComponent owner)
    {
        m_owner = owner;

        if (m_owner != null)
        {
            m_rumbleController =
                m_owner.GetComponent<PlayerRumbleController>();
        }
    }

    /// <summary>
    /// 空中攻撃を開始します。
    /// </summary>
    /// <param name="crossFadeFromActionID">
    /// 攻撃音へクロスフェードする遷移元ActionID。
    /// NONEの場合は通常再生します。
    /// </param>
    public void StartAttack(
        PlayerAudioActionID crossFadeFromActionID =
            PlayerAudioActionID.NONE)
    {
        if (IsActive ||
            !PlayerContinuousAttack.CanReachFirstHitTick(m_owner, true))
        {
            return;
        }

        m_isBoostAttack =
            m_owner.IsBoostSuspended &&
            m_owner.SuspendedBoostGaugeRate > 0.0f;

        m_audioActionID =
            PlayerAudioActionUtility.GetAttackActionID(
                m_isBoostAttack);

        StartAttackAudio(
            crossFadeFromActionID);

        m_attack =
            new PlayerAirAttack(
                m_owner);

        m_attack.StartAttack();

        // 地上攻撃と同様に、
        // 通常攻撃 / ブースト攻撃に対応した振動を開始します。
        m_rumbleController?.StartAttackRumble(
            m_isBoostAttack);
    }

    /// <summary>
    /// 空中攻撃を更新し、現在のヒット状態を振動へ反映します。
    /// </summary>
    /// <param name="deltaTime">物理更新時間。</param>
    /// <returns>
    /// true：攻撃を継続します。
    /// false：攻撃終了または未開始です。
    /// </returns>
    public bool UpdateAttack(
        float deltaTime)
    {
        if (m_attack == null)
        {
            return false;
        }

        bool canContinue =
            m_attack.UpdateAttack(
                deltaTime);

        if (!canContinue)
        {
            return false;
        }

        bool isHitting =
            m_owner.AttackController
                .IsHittingAnyTarget();

        // 地上攻撃と同様に、
        // 命中中だけヒット用振動へ切り替えます。
        m_rumbleController?.SetAttackHitState(
            isHitting);

        return true;
    }

    /// <summary>
    /// 空中攻撃を終了します。
    /// </summary>
    /// <param name="crossFadeToActionID">
    /// 攻撃終了後にクロスフェードする遷移先ActionID。
    /// NONEの場合は攻撃音を通常終了します。
    /// </param>
    /// <param name="startTargetFromLoop">
    /// true：遷移先のSTARTを飛ばしてLOOPへ復帰します。
    /// false：遷移先のSTARTから再生します。
    /// </param>
    public void StopAttack(
        PlayerAudioActionID crossFadeToActionID =
            PlayerAudioActionID.NONE,
        bool startTargetFromLoop = false)
    {
        if (m_attack == null)
        {
            return;
        }

        m_attack.StopAttack();
        m_attack = null;
        m_isBoostAttack = false;

        // 空中攻撃終了時に基本振動を停止します。
        m_rumbleController?.StopAttackRumble();

        if (m_audioActionID ==
            PlayerAudioActionID.NONE)
        {
            return;
        }

        bool hasCrossFaded = false;

        if (crossFadeToActionID !=
            PlayerAudioActionID.NONE)
        {
            hasCrossFaded =
                startTargetFromLoop
                    ? PlayerAudioActionUtility
                        .CrossFadeSequentialToLoop(
                            m_owner,
                            m_audioActionID,
                            crossFadeToActionID)
                    : PlayerAudioActionUtility
                        .CrossFadeSequential(
                            m_owner,
                            m_audioActionID,
                            crossFadeToActionID);
        }

        if (!hasCrossFaded)
        {
            PlayerAudioActionUtility.StopSequential(
                m_owner,
                m_audioActionID);

            if (crossFadeToActionID !=
                PlayerAudioActionID.NONE)
            {
                if (startTargetFromLoop)
                {
                    PlayerAudioActionUtility
                        .PlaySequentialFromLoop(
                            m_owner,
                            crossFadeToActionID);
                }
                else
                {
                    PlayerAudioActionUtility
                        .PlaySequential(
                            m_owner,
                            crossFadeToActionID);
                }
            }
        }

        m_audioActionID =
            PlayerAudioActionID.NONE;
    }

    /// <summary>
    /// 指定した継続音から攻撃音へクロスフェードして開始します。
    /// </summary>
    /// <param name="sourceActionID">遷移元ActionID。</param>
    private void StartAttackAudio(
        PlayerAudioActionID sourceActionID)
    {
        if (sourceActionID !=
                PlayerAudioActionID.NONE &&
            PlayerAudioActionUtility.CrossFadeSequential(
                m_owner,
                sourceActionID,
                m_audioActionID))
        {
            return;
        }

        // ブースト攻撃音が未登録の場合は、
        // 通常攻撃音へクロスフェードしてフォールバックします。
        if (sourceActionID !=
                PlayerAudioActionID.NONE &&
            m_audioActionID ==
                PlayerAudioActionID.ATTACKING_BOOST &&
            PlayerAudioActionUtility.CrossFadeSequential(
                m_owner,
                sourceActionID,
                PlayerAudioActionID.ATTACKING_NORMAL))
        {
            m_audioActionID =
                PlayerAudioActionID.ATTACKING_NORMAL;

            return;
        }

        bool hasPlayed =
            PlayerAudioActionUtility.PlaySequential(
                m_owner,
                m_audioActionID);

        if (hasPlayed ||
            m_audioActionID !=
                PlayerAudioActionID.ATTACKING_BOOST)
        {
            return;
        }

        m_audioActionID =
            PlayerAudioActionID.ATTACKING_NORMAL;

        PlayerAudioActionUtility.PlaySequential(
            m_owner,
            m_audioActionID);
    }
}
