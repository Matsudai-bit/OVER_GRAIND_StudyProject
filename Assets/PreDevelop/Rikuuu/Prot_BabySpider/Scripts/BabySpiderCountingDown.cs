using UnityEngine;

public class BabySpiderCountingDown : StateBase<BabySpider>
{
    // プレイヤーのTransform
    private Transform m_playerTransform;

    // カウントダウン
    private float m_countDown = 0.0f;

    // ---------------------------------------------------------------
    // ステート共通処理
    // ---------------------------------------------------------------

    /// <summary>
    /// 状態開始時に呼ばれる
    /// </summary>
    protected override void OnStartState()
    {
        // プレイヤーのTransformの取得
        m_playerTransform = Owner.GetPlayerTransform();

        // カウントダウンの初期化
        m_countDown = Owner.Parameter.ExplodeCountTime;
    }

    /// <summary>
    /// 一定間隔の更新処理
    /// </summary>
    protected override void OnFixedUpdate()
    {
    }

    /// <summary>
    /// 毎フレームの更新処理
    /// </summary>
    /// <param name="deltaTime">前フレームからの経過時間</param>
    protected override void OnUpdate(float deltaTime)
    {
        // カウントダウン ----------------------------------------------------------

        // カウントを減らす
        m_countDown -= deltaTime;
        // 0以下になったら
        if(m_countDown <= 0.0f)
        {
            // 爆発状態に移行する
            Machine.ChangeState<BabySpiderExploding>();
        }

        // 範囲外にいるか ----------------------------------------------------------

        // 距離の2乗を求める
        float sqrDistance =
            (
                m_playerTransform.position -
                Owner.transform.position
            ).sqrMagnitude;

        // 範囲の2乗と比較
        float range = Owner.Parameter.ChaseRange;
        if (sqrDistance >= range * range)
        {
            // 追跡状態に遷移する
            Machine.ChangeState<BabySpiderChasing>();
        }
    }

    /// <summary>
    /// 描画処理
    /// </summary>
    protected override void OnDraw()
    {
    }

    /// <summary>
    /// 状態終了時に呼ばれる
    /// </summary>
    protected override void OnExitState()
    {
    }
}
