using UnityEngine;
using UnityEngine.InputSystem;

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

    /// <summary>デバッグモード中に設定キーで電気被弾を再現します。</summary>
    private void Update()
    {
#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (!m_debugMode || m_parameterAsset == null || m_parameterAsset.DebugKey == Key.None ||
            Keyboard.current == null || !Keyboard.current[m_parameterAsset.DebugKey].wasPressedThisFrame)
        {
            return;
        }

        if (m_applyDebugDamage)
        {
            m_health.TryTakeDamage(Mathf.Max(1, m_debugDamage), transform.position + transform.forward,
                null, m_parameterAsset.ElectricAttackIdentifier);
        }
        else if (m_stateMachine != null && m_stateMachine.IsInitialized && !m_stateMachine.IsInvincible)
        {
            ApplyDebuff();
            m_stateMachine.TryStartStationaryHitReaction(transform.position + transform.forward);
        }
#endif
    }

    /// <summary>指定された攻撃が電気属性か判定します。</summary>
    /// <returns>true: 電気属性。false: それ以外。</returns>
    public bool IsElectricAttack(AttackIdentifier attackIdentifier)
    {
        return m_parameterAsset != null && m_parameterAsset.ElectricAttackIdentifier != null &&
            attackIdentifier == m_parameterAsset.ElectricAttackIdentifier;
    }

    /// <summary>被弾した場所に応じてデバフの終了時刻を設定します。</summary>
    public void ApplyDebuff()
    {
        if (m_parameterAsset == null) return;
        PlayerElectricDebuffSettings settings = m_grindController != null && m_grindController.IsGrinding
            ? m_parameterAsset.RailSettings : m_parameterAsset.GroundSettings;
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
        m_jumpLockEndTime = 0f;
        m_chargeLockEndTime = 0f;
        m_speedSlowEndTime = 0f;
    }
}
