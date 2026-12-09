using System;
using UnityEngine;

/// <summary>キックバックの発動条件、爆発、離脱、スローモーション設定を保持します。</summary>
[CreateAssetMenu(fileName = "PlayerKickbackParameter", menuName = "Game/Parameters/Player/Kickback")]
public sealed class PlayerKickbackParameterAsset : ScriptableObject
{
    /// <summary>ブーストランクごとの離脱と再チャージ設定です。</summary>
    [Serializable]
    public sealed class RankSettings
    {
        [SerializeField, Min(0.0f)] private float m_retreatDistance = 5.0f;
        [SerializeField, Min(0.0f)] private float m_rechargeMultiplier = 1.0f;
        [SerializeField, Min(0.1f)] private float m_slowMotionDuration = 2.0f;

        public float RetreatDistance => Mathf.Max(0.0f, m_retreatDistance);
        public float RechargeMultiplier => Mathf.Max(0.0f, m_rechargeMultiplier);
        public float SlowMotionDuration => Mathf.Max(0.1f, m_slowMotionDuration);
    }

    [SerializeField, Range(0.0f, 1.0f)] private float m_requiredGaugeRate = 0.2f;
    [SerializeField, Range(0.1f, 1.0f)] private float m_backwardInputThreshold = 0.5f;
    [SerializeField, Range(0.01f, 1.0f)] private float m_slowMotionScale = 0.25f;
    [SerializeField, Min(0.1f)] private float m_noChargeTimeout = 1.5f;
    [SerializeField, Min(0.0f)] private float m_naturalLandingDelay = 0.1f;

    [SerializeField, Min(0.0f)] private float m_launchHeight = 2.0f;
    [SerializeField, Min(0.0f)] private float m_airFacingTurnSpeed = 360.0f;
    [SerializeField, Min(0.0f)] private float m_explosionForwardOffset = 1.0f;
    [SerializeField, Min(0.0f)] private float m_explosionRadius = 3.0f;
    [SerializeField, Min(0)] private int m_explosionDamage = 30;
    [SerializeField] private LayerMask m_explosionTargetLayers = ~0;
    [SerializeField] private GameObject m_explosionEffectPrefab;
    [SerializeField, Min(0.1f)] private float m_explosionEffectLifetime = 5.0f;

    [SerializeField, Min(0.1f)] private float m_groundProbeStartHeight = 2.0f;
    [SerializeField, Min(0.1f)] private float m_groundProbeDistance = 30.0f;
    [SerializeField, Min(0.0f)] private float m_landingClearance = 0.1f;

    [SerializeField] private RankSettings m_rank1Settings = new();
    [SerializeField] private RankSettings m_rank2Settings = new();
    [SerializeField] private RankSettings m_rank3Settings = new();

    public float RequiredGaugeRate => Mathf.Clamp01(m_requiredGaugeRate);
    public float BackwardInputThreshold => Mathf.Clamp(m_backwardInputThreshold, 0.1f, 1.0f);
    public float SlowMotionScale => Mathf.Clamp(m_slowMotionScale, 0.01f, 1.0f);
    public float NoChargeTimeout => Mathf.Max(0.1f, m_noChargeTimeout);
    public float NaturalLandingDelay => Mathf.Max(0.0f, m_naturalLandingDelay);
    public float LaunchHeight => Mathf.Max(0.0f, m_launchHeight);
    public float AirFacingTurnSpeed => Mathf.Max(0.0f, m_airFacingTurnSpeed);
    public float ExplosionForwardOffset => Mathf.Max(0.0f, m_explosionForwardOffset);
    public float ExplosionRadius => Mathf.Max(0.0f, m_explosionRadius);
    public int ExplosionDamage => Mathf.Max(0, m_explosionDamage);
    public LayerMask ExplosionTargetLayers => m_explosionTargetLayers;
    public GameObject ExplosionEffectPrefab => m_explosionEffectPrefab;
    public float ExplosionEffectLifetime => Mathf.Max(0.1f, m_explosionEffectLifetime);
    public float GroundProbeStartHeight => Mathf.Max(0.1f, m_groundProbeStartHeight);
    public float GroundProbeDistance => Mathf.Max(0.1f, m_groundProbeDistance);
    public float LandingClearance => Mathf.Max(0.0f, m_landingClearance);

    /// <summary>指定ランクに対応する設定を取得します。</summary>
    /// <returns>ランク設定。未設定ならランク1を返します。</returns>
    public RankSettings GetSettings(PlayerBoostRank rank)
    {
        return rank switch
        {
            PlayerBoostRank.RANK_2 => m_rank2Settings ?? m_rank1Settings,
            PlayerBoostRank.RANK_3 => m_rank3Settings ?? m_rank1Settings,
            _ => m_rank1Settings
        };
    }
}
