using System.Collections.Generic;
using UnityEngine;

/// <summary>キックバックのランク設定、爆発、着地を担当します。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Rigidbody))]
public sealed class PlayerKickbackController : MonoBehaviour
{
    [SerializeField] private PlayerKickbackParameterAsset m_parameterAsset;
    [SerializeField] private LocalTimeScaleManager m_timeScaleManager;
    [SerializeField] private GameplaySequenceChangedEvent m_sequenceChangedEvent;

    private Rigidbody m_rigidbody;

    public PlayerKickbackParameterAsset Parameters => m_parameterAsset;
    public GameplaySequenceChangedEvent SequenceChangedEvent => m_sequenceChangedEvent;
    public bool IsConfigured => m_parameterAsset != null;
    public float RequiredGaugeRate => m_parameterAsset.RequiredGaugeRate;
    public float NoChargeTimeout => m_parameterAsset.NoChargeTimeout;
    public float BackwardInputThreshold => m_parameterAsset.BackwardInputThreshold;

    /// <summary>物理コンポーネントを取得します。</summary>
    private void Awake()
    {
        m_rigidbody = GetComponent<Rigidbody>();
        if (m_parameterAsset == null)
            Debug.LogError("キックバック設定アセットがありません。", this);
        if (m_timeScaleManager == null)
            m_timeScaleManager = LocalTimeScaleManager.Instance;
        if (m_timeScaleManager == null)
            m_timeScaleManager = new GameObject("LocalTimeScaleManager")
                .AddComponent<LocalTimeScaleManager>();
    }

    /// <summary>プレイヤーが無効化された場合も時間倍率を復帰します。</summary>
    private void OnDisable() => EndSlowMotion();

    /// <summary>指定ランクの設定を返します。</summary>
    public PlayerKickbackParameterAsset.RankSettings GetSettings(PlayerBoostRank rank) =>
        m_parameterAsset.GetSettings(rank);

    /// <summary>全体スローモーションを開始します。</summary>
    public void BeginSlowMotion()
    {
        if (m_timeScaleManager != null)
            m_timeScaleManager.BeginGlobalSlowMotion(m_parameterAsset.SlowMotionScale);
        else
            Debug.LogError("LocalTimeScaleManager を設定してください。", this);
    }

    /// <summary>全体スローモーションを解除します。</summary>
    public void EndSlowMotion() => m_timeScaleManager?.EndGlobalSlowMotion();

    /// <summary>離脱初速を設定します。</summary>
    public void Launch(PlayerMotor motor, PlayerKickbackParameterAsset.RankSettings settings)
    {
        float duration = settings.SlowMotionDuration;
        Vector3 backward = -transform.forward;
        backward.y = 0.0f;
        Vector3 velocity = backward.normalized *
            (settings.RetreatDistance / (duration * m_parameterAsset.SlowMotionScale));
        velocity.y = m_parameterAsset.LaunchHeight / m_parameterAsset.SlowMotionScale;
        motor.SetWorldVelocity(velocity);
    }

    /// <summary>制限時間後は水平移動と上昇を止め、物理演算による落下へ移します。</summary>
    public void BeginDescent()
    {
        Vector3 velocity = m_rigidbody.linearVelocity;
        m_rigidbody.linearVelocity = new Vector3(0.0f, Mathf.Min(velocity.y, 0.0f), 0.0f);
    }

    /// <summary>離脱距離に達した後は水平移動だけを止め、自然な上昇と落下を続けます。</summary>
    public void StopRetreatHorizontal()
    {
        Vector3 velocity = m_rigidbody.linearVelocity;
        m_rigidbody.linearVelocity = new Vector3(0.0f, velocity.y, 0.0f);
    }

    /// <summary>離脱速度を変えず、Lスティックの方向へPlayer本体だけを回します。</summary>
    /// <param name="worldDirection">カメラ基準で変換した水平入力方向。</param>
    public void TurnFacingInAir(Vector3 worldDirection)
    {
        worldDirection.y = 0.0f;
        if (worldDirection.sqrMagnitude <= 0.0f) return;

        Quaternion targetRotation = Quaternion.LookRotation(worldDirection, Vector3.up);
        Quaternion nextRotation = Quaternion.RotateTowards(
            m_rigidbody.rotation, targetRotation,
            m_parameterAsset.AirFacingTurnSpeed * Time.fixedUnscaledDeltaTime);
        m_rigidbody.MoveRotation(nextRotation);
    }

    /// <summary>前方へ一度だけ爆発ダメージを与えます。</summary>
    public void Explode()
    {
        Vector3 center = transform.position + transform.forward * m_parameterAsset.ExplosionForwardOffset;
        if (m_parameterAsset.ExplosionEffectPrefab != null)
        {
            GameObject effect = Instantiate(m_parameterAsset.ExplosionEffectPrefab, center, Quaternion.identity);
            Destroy(effect, m_parameterAsset.ExplosionEffectLifetime);
        }

        Collider[] targets = Physics.OverlapSphere(center, m_parameterAsset.ExplosionRadius,
            m_parameterAsset.ExplosionTargetLayers, QueryTriggerInteraction.Collide);
        HashSet<int> damagedTargets = new();
        AttackDamageData damage = new AttackDamageData(m_parameterAsset.ExplosionDamage)
            .WithSourceFacingDirection(transform.forward);
        foreach (Collider target in targets)
        {
            if (target.transform.IsChildOf(transform.root)) continue;
            Hurtbox hurtbox = target.GetComponent<Hurtbox>();
            if (hurtbox == null) hurtbox = target.GetComponentInParent<Hurtbox>();
            if (hurtbox == null || !hurtbox.CanReceiveDamage) continue;
            int receiverId = hurtbox.GetDamageReceiverInstanceId();
            if (!damagedTargets.Add(receiverId)) continue;
            hurtbox.TryTakeDamage(damage, center);
        }
    }

    /// <summary>足元に地面があれば即座に着地位置へ移します。</summary>
    /// <param name="groundLayers">着地先の地面レイヤー。</param>
    /// <param name="force">true：探索距離の制限なく地面を探す。false：設定距離内を探す。</param>
    /// <returns>true：地面を検出。false：地面がない。</returns>
    public bool TryLand(LayerMask groundLayers, bool force = false)
    {
        Vector3 origin = m_rigidbody.position + Vector3.up * m_parameterAsset.GroundProbeStartHeight;
        float probeDistance = force ? Mathf.Infinity : m_parameterAsset.GroundProbeDistance;
        if (!Physics.Raycast(origin, Vector3.down, out RaycastHit hit, probeDistance,
                groundLayers, QueryTriggerInteraction.Ignore)) return false;
        m_rigidbody.position = hit.point + Vector3.up * m_parameterAsset.LandingClearance;
        m_rigidbody.linearVelocity = Vector3.zero;
        return true;
    }
}
