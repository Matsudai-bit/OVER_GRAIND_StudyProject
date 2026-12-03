using UnityEngine;

/// <summary>
/// 爆発エフェクトや攻撃判定などにアタッチし、霧を吹き飛ばすためのコンポーネントです。
/// </summary>
public class GroundFogBlastEmitter : MonoBehaviour
{
    /// <summary>
    /// オブジェクト有効化時に自動で吹き飛ばしを発生させるかどうか。
    /// </summary>
    [SerializeField]
    private bool m_triggerOnEnable = true;

    /// <summary>
    /// 吹き飛ばしの影響半径（メートル）。
    /// </summary>
    [SerializeField]
    [Range(0.5f, 30.0f)]
    private float m_blastRadius = 5.0f;

    /// <summary>
    /// 放射状に押し出す速度の強さ（m/s）。
    /// </summary>
    [SerializeField]
    [Range(1.0f, 40.0f)]
    private float m_blastStrength = 18.0f;

    /// <summary>
    /// 中心付近の霧密度を直接吹き飛ばす割合（0〜1）。
    /// </summary>
    [SerializeField]
    [Range(0.0f, 1.0f)]
    private float m_densityClear = 0.9f;

    /// <summary>
    /// 対象の霧コントローラー（未設定時はアクティブなインスタンスを自動参照）。
    /// </summary>
    [SerializeField]
    private GroundFogController m_targetController;

    private void OnEnable()
    {
        if (m_triggerOnEnable)
        {
            EmitBlast();
        }
    }

    /// <summary>
    /// 現在のオブジェクト位置から霧の吹き飛ばしを発生させます。
    /// </summary>
    public void EmitBlast()
    {
        GroundFogController controller = m_targetController != null
            ? m_targetController
            : GroundFogController.ActiveInstance;

        if (controller == null)
        {
            return;
        }

        controller.TriggerBlast(transform.position, m_blastRadius, m_blastStrength, m_densityClear);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1.0f, 0.4f, 0.1f, 0.6f);
        Gizmos.DrawWireSphere(transform.position, m_blastRadius);
    }
}