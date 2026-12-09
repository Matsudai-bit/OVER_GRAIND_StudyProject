using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Boss2の電気被弾の種類です。</summary>
public enum PlayerElectricHitType
{
    STATIONARY,
    KNOCKBACK
}

/// <summary>電気属性被弾の判定と一時的な操作制限を管理します。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(PlayerHealth), typeof(PlayerStateMachineComponent))]
public sealed class PlayerElectricDamageController : MonoBehaviour
{
    [SerializeField] private PlayerElectricDamageParameterAsset m_parameterAsset;
    [SerializeField] private bool m_debugMode;
    [SerializeField, Min(1)] private int m_debugDamage = 1;
    [SerializeField] private bool m_applyDebugDamage;

    private PlayerHealth m_health;
    private PlayerInputReader m_inputReader;
    private PlayerStateMachineComponent m_stateMachine;
    private SplineGrindController m_grindController;
    private float m_jumpLockEndTime;
    private float m_chargeLockEndTime;
    private float m_speedSlowEndTime;
    private float m_speedReduction;
    private PlayerElectricDebuffSettings m_pendingDebuffSettings;

    /// <summary>ジャンプが制限されているか取得します。</summary>
    public bool IsJumpLocked => Time.time < m_jumpLockEndTime;
    /// <summary>チャージが制限されているか取得します。</summary>
    public bool IsChargeLocked => Time.time < m_chargeLockEndTime;

    /// <summary>同じプレイヤーの参照を取得します。</summary>
    private void Awake()
    {
        m_health = GetComponent<PlayerHealth>();
        m_inputReader = GetComponent<PlayerInputReader>();
        m_stateMachine = GetComponent<PlayerStateMachineComponent>();
        m_grindController = GetComponent<SplineGrindController>();
    }

    /// <summary>被弾ステートの終了通知を購読します。</summary>
    private void OnEnable()
    {
        if (m_stateMachine == null) m_stateMachine = GetComponent<PlayerStateMachineComponent>();
        if (m_stateMachine != null) m_stateMachine.HitReactionEnded += HandleHitReactionEnded;
    }

    /// <summary>デバッグモード中に設定キーで電気被弾を再現します。</summary>
    private void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!m_debugMode || m_parameterAsset == null || Keyboard.current == null)
        {
            return;
        }

        bool stationaryPressed = m_parameterAsset.DebugKey != Key.None &&
            Keyboard.current[m_parameterAsset.DebugKey].wasPressedThisFrame;
        bool knockbackPressed = m_parameterAsset.KnockbackDebugKey != Key.None &&
            Keyboard.current[m_parameterAsset.KnockbackDebugKey].wasPressedThisFrame;
        if (!stationaryPressed && !knockbackPressed) return;

        PlayerElectricHitType hitType = knockbackPressed
            ? PlayerElectricHitType.KNOCKBACK : PlayerElectricHitType.STATIONARY;
        AttackIdentifier attackIdentifier = hitType == PlayerElectricHitType.KNOCKBACK
            ? m_parameterAsset.KnockbackAttackIdentifier : m_parameterAsset.ElectricAttackIdentifier;
        Vector3 attackCenter = transform.position + transform.forward;
        if (m_applyDebugDamage)
        {
            if (m_health != null && attackIdentifier != null)
                m_health.TryTakeDamage(Mathf.Max(1, m_debugDamage), attackCenter, null, attackIdentifier);
        }
        else if (m_stateMachine != null && m_stateMachine.IsInitialized && !m_stateMachine.IsInvincible)
        {
            StartHitReaction(hitType, attackCenter);
        }
#endif
    }

    /// <summary>攻撃IDからBoss2の電気被弾の種類を取得します。</summary>
    /// <param name="attackIdentifier">受けた攻撃のID。</param>
    /// <param name="hitType">一致した電気被弾の種類。</param>
    /// <returns>true: 電気被弾として登録済み。false: 未登録。</returns>
    public bool TryGetHitType(AttackIdentifier attackIdentifier, out PlayerElectricHitType hitType)
    {
        hitType = PlayerElectricHitType.STATIONARY;
        if (m_parameterAsset == null || attackIdentifier == null) return false;
        if (attackIdentifier == m_parameterAsset.ElectricAttackIdentifier) return true;
        if (attackIdentifier != m_parameterAsset.KnockbackAttackIdentifier) return false;
        hitType = PlayerElectricHitType.KNOCKBACK;
        return true;
    }

    /// <summary>電気被弾を開始し、種類に応じてマヒを即時または吹き飛び後に付与します。</summary>
    /// <param name="hitType">被弾の種類。</param>
    /// <param name="attackCenter">攻撃の中心位置。</param>
    /// <returns>true: 被弾を開始した。false: 開始できなかった。</returns>
    public bool StartHitReaction(PlayerElectricHitType hitType, Vector3 attackCenter)
    {
        if (m_parameterAsset == null || m_stateMachine == null) return false;
        // 被弾ステートの開始時にグラインドが終了するため、先に設定を選びます。
        PlayerElectricDebuffSettings settings = m_grindController != null && m_grindController.IsGrinding
            ? m_parameterAsset.RailSettings : m_parameterAsset.GroundSettings;
        if (hitType == PlayerElectricHitType.STATIONARY)
        {
            bool started = m_stateMachine.TryStartStationaryHitReaction(attackCenter);
            if (started) ApplyDebuff(settings);
            return started;
        }

        // レール上かどうかは吹き飛びによる離脱前に確定します。
        m_pendingDebuffSettings = settings;
        bool knockbackStarted = m_stateMachine.TryStartHitReaction(attackCenter,
            m_parameterAsset.KnockbackProfile, m_parameterAsset.KnockbackAttackIdentifier);
        if (!knockbackStarted) m_pendingDebuffSettings = null;
        return knockbackStarted;
    }

    /// <summary>吹き飛び被弾の終了後、保留していたマヒを付与します。</summary>
    private void HandleHitReactionEnded()
    {
        PlayerElectricDebuffSettings settings = m_pendingDebuffSettings;
        m_pendingDebuffSettings = null;
        if (settings != null && isActiveAndEnabled) ApplyDebuff(settings);
    }

    /// <summary>地上・レール共通のマヒ効果を付与します。</summary>
    private void ApplyDebuff(PlayerElectricDebuffSettings settings)
    {
        if (settings == null) return;

        float now = Time.time;
        m_speedReduction = now < m_speedSlowEndTime
            ? Mathf.Max(m_speedReduction, settings.MaxSpeedReduction)
            : settings.MaxSpeedReduction;
        m_jumpLockEndTime = Mathf.Max(m_jumpLockEndTime, now + settings.JumpLockDuration);
        m_chargeLockEndTime = Mathf.Max(m_chargeLockEndTime, now + settings.ChargeLockDuration);
        m_speedSlowEndTime = Mathf.Max(m_speedSlowEndTime, now + settings.SpeedSlowDuration);
        if (m_inputReader != null)
        {
            m_inputReader.SuppressJumpUntilRelease();
            m_inputReader.SuppressRailChargeUntilRelease();
            m_inputReader.DiscardVBoostPendingInput();
        }
    }

    /// <summary>デバフ中の最大移動速度を取得します。</summary>
    /// <param name="baseSpeed">本来の最大移動速度。</param>
    /// <returns>低下量を適用した最大移動速度。</returns>
    public float GetMaximumSpeed(float baseSpeed)
    {
        return Mathf.Max(0f, baseSpeed - (Time.time < m_speedSlowEndTime ? m_speedReduction : 0f));
    }

    /// <summary>無効化時に残っている制限を解除します。</summary>
    private void OnDisable()
    {
        if (m_stateMachine != null) m_stateMachine.HitReactionEnded -= HandleHitReactionEnded;
        m_pendingDebuffSettings = null;
        m_jumpLockEndTime = 0f;
        m_chargeLockEndTime = 0f;
        m_speedSlowEndTime = 0f;
    }
}
