using UnityEngine;

public class BabySpider : MonoBehaviour
{
    [Header("パラメータ")]
    [SerializeField]
    // パラメータ
    public BabySpiderParameter Parameter;

    [Header("攻撃判定")]
    [SerializeField]
    // 攻撃判定
    public AttackHitbox AttackHitbox;

    // ステートマシーン
    private StateMachine<BabySpider> m_stateMachine;

    private void Start()
    {
        // ステートマシーンの初期化
        m_stateMachine = new StateMachine<BabySpider>(this);
        // 初期ステートの決定
        m_stateMachine.ChangeState<BabySpiderIdling>();

        // 攻撃判定の無効化
        AttackHitbox.DisableHitbox();
    }

    private void Update()
    {
        // ステートマシーンの更新
        m_stateMachine.Update(Time.deltaTime);
    }

    public Transform GetPlayerTransform()
    {
        return PlayerLocator.GetPlayer();
    }
}
