using UnityEngine;

/// <summary>
/// プレイヤー固有のHP処理を管理します。
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(Health))]
public sealed class PlayerHealth : MonoBehaviour, IDirectionalDamageable
{
    // 共通HP
    private Health m_health;
    private PlayerStateMachineComponent m_stateMachine;
    private PlayerInputReader m_inputReader;
    private PlayerElectricDamageController m_electricDamageController;

    [SerializeField]
    private Hurtbox m_hurtbox;

    /// <summary>
    /// 共通HPを取得します。
    /// </summary>
    public Health Health => m_health;

    /// <summary>HPと被弾状態の管理コンポーネントを取得します。</summary>
    private void Awake()
    {
        m_health = GetComponent<Health>();
        m_stateMachine = GetComponent<PlayerStateMachineComponent>();
        m_inputReader = GetComponent<PlayerInputReader>();
        m_electricDamageController = GetComponent<PlayerElectricDamageController>();

    }

    /// <summary>死亡通知を購読します。</summary>
    private void OnEnable()
    {
        if (m_health == null)
        {
            return;
        }

        m_health.Died += HandleDied;
    }

    /// <summary>死亡通知の購読を解除します。</summary>
    private void OnDisable()
    {
        if (m_health == null)
        {
            return;
        }

        m_health.Died -= HandleDied;
    }


    /// <summary>
    /// プレイヤーのHPを回復します。
    /// </summary>
    /// <param name="healAmount">回復するHP量。</param>
    public void Heal(int healAmount)
    {
        m_health.Heal(healAmount);
    }

    /// <summary>
    /// プレイヤーが死亡したときの処理を実行します。
    /// </summary>
    private void HandleDied()
    {
        Debug.Log("プレイヤーが死亡しました。", this);

        // 入力無効化、死亡ステートへの変更などを実行
    }

    /// <summary>攻撃位置を持たないダメージを受け、前方からの被弾として処理します。</summary>
    public void TakeDamage(AttackDamageData damageData)
    {
        TryTakeDamage(
            damageData,
            transform.position + transform.forward);
    }

    /// <summary>無敵・死亡中を除き、HPを減らして攻撃中心から吹き飛ばします。</summary>
    public bool TryTakeDamage(
        AttackDamageData damageData,
        Vector3 attackCenter)
    {
        return TryTakeDamage(damageData, attackCenter, null);
    }

    /// <summary>攻撃別のノックバック設定を指定して、通常の無敵・HP判定を通して被弾します。</summary>
    public bool TryTakeDamage(
        AttackDamageData damageData,
        Vector3 attackCenter,
        PlayerKnockbackProfile profile)
    {
        if (damageData.Damage <= 0 ||
            m_health == null ||
            !m_health.IsInitialized ||
            m_health.IsDead ||
            (m_hurtbox != null && !m_hurtbox.CanReceiveDamage) ||
            (m_inputReader != null && !m_inputReader.IsControlAvailable) ||
            (m_stateMachine != null && m_stateMachine.IsInvincible))
        {
            return false;
        }

        // HP変更イベントから別の攻撃が発生しても、先に無敵化して多重被弾を防ぎます。
        bool isElectricAttack = m_electricDamageController != null &&
            m_electricDamageController.IsElectricAttack(damageData.AttackIdentifier);
        if (isElectricAttack)
        {
            // 被弾ステートがレールを解除する前に現在の場所を判定します。
            m_electricDamageController.ApplyDebuff();
        }

        if (m_stateMachine != null)
        {
            if (isElectricAttack)
                m_stateMachine.TryStartStationaryHitReaction(attackCenter);
            else
                m_stateMachine.TryStartHitReaction(attackCenter, profile, damageData.AttackIdentifier);
        }

        m_health.TakeDamage(damageData.Damage);
        return true;
    }

    /// <summary>
    /// ダメージ量から攻撃情報を生成して被弾します。
    /// </summary>
    /// <param name="damage">受けるダメージ量。</param>
    /// <param name="attackCenter">攻撃中心のワールド座標。</param>
    /// <param name="profile">使用するノックバックプロファイル。</param>
    /// <param name="attackIdentifier">受けた攻撃のID。</param>
    /// <returns>true：ダメージを受け付けた。false：ダメージを拒否した。</returns>
    public bool TryTakeDamage(
        int damage,
        Vector3 attackCenter,
        PlayerKnockbackProfile profile = null,
        AttackIdentifier attackIdentifier = null)
    {
        return TryTakeDamage(
            new AttackDamageData(damage, attackIdentifier),
            attackCenter,
            profile);
    }
}
