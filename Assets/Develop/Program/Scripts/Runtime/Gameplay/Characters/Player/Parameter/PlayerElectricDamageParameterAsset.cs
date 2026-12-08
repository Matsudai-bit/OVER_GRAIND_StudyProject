using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>地上またはレール上で受ける電気デバフの設定です。</summary>
[Serializable]
public sealed class PlayerElectricDebuffSettings
{
    [SerializeField, Min(0f)] private float m_jumpLockDuration = 3f;
    [SerializeField, Min(0f)] private float m_chargeLockDuration = 3f;
    [SerializeField, Min(0f)] private float m_speedSlowDuration = 3f;
    [SerializeField, Min(0f)] private float m_maxSpeedReduction = 5f;

    /// <summary>ジャンプ禁止時間を取得します。</summary>
    public float JumpLockDuration => Mathf.Max(0f, m_jumpLockDuration);
    /// <summary>チャージ禁止時間を取得します。</summary>
    public float ChargeLockDuration => Mathf.Max(0f, m_chargeLockDuration);
    /// <summary>最大速度低下時間を取得します。</summary>
    public float SpeedSlowDuration => Mathf.Max(0f, m_speedSlowDuration);
    /// <summary>最大速度の低下量を取得します。</summary>
    public float MaxSpeedReduction => Mathf.Max(0f, m_maxSpeedReduction);
}

/// <summary>電気属性攻撃の識別と地上・レール上のデバフ設定を保持します。</summary>
[CreateAssetMenu(fileName = "PlayerElectricDamageParameter", menuName = "Game/Parameters/Player/Electric Damage")]
public sealed class PlayerElectricDamageParameterAsset : ScriptableObject
{
    [SerializeField] private AttackIdentifier m_electricAttackIdentifier;
    [SerializeField] private PlayerElectricDebuffSettings m_groundSettings = new PlayerElectricDebuffSettings();
    [SerializeField] private PlayerElectricDebuffSettings m_railSettings = new PlayerElectricDebuffSettings();
    [SerializeField] private Key m_debugKey = Key.F9;

    /// <summary>電気属性攻撃のIDを取得します。</summary>
    public AttackIdentifier ElectricAttackIdentifier => m_electricAttackIdentifier;
    /// <summary>地上用の設定を取得します。</summary>
    public PlayerElectricDebuffSettings GroundSettings => m_groundSettings;
    /// <summary>レール用の設定を取得します。</summary>
    public PlayerElectricDebuffSettings RailSettings => m_railSettings;
    /// <summary>デバッグ被弾キーを取得します。</summary>
    public Key DebugKey => m_debugKey;
}
