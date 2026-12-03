using UnityEngine;

/// <summary>レール上の減速度とダッシュ持続時間を設定します。蓄積量と速度は共通のブースト設定を使用します。</summary>
[CreateAssetMenu(fileName = "PlayerRailGrindChargeParameter", menuName = "Game/Parameters/Player/Rail Grind Charge")]
public sealed class PlayerRailGrindChargeParameterAsset : ScriptableObject
{
    [SerializeField, Min(0.0f)] private float m_deceleration = 30.0f;
    [SerializeField, Min(0.01f)] private float m_dashDuration = 2.0f;

    /// <summary>チャージ開始時の減速度です。</summary>
    public float Deceleration => Mathf.Max(0.0f, m_deceleration);

    /// <summary>満充電時にレール上のダッシュを維持する秒数です。</summary>
    public float DashDuration => Mathf.Max(0.01f, m_dashDuration);
}
