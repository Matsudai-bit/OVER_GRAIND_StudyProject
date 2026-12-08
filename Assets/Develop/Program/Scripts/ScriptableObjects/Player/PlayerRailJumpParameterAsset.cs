using UnityEngine;

/// <summary>レールジャンプの初速・角度・入力判定を共有データとして保持します。</summary>
[CreateAssetMenu(fileName = "PlayerRailJumpParameter", menuName = "Game/Parameters/Player/Rail Jump Parameter")]
public sealed class PlayerRailJumpParameterAsset : ScriptableObject
{
    [SerializeField]
    private PlayerRailJumpParameters m_parameters = new PlayerRailJumpParameters();

    [SerializeField] private PlayerRailTransferParameters m_transferParameters = new PlayerRailTransferParameters();

    /// <summary>ジャンプの調整値を取得します。</summary>
    public PlayerRailJumpParameters Parameters =>
        m_parameters ?? (m_parameters = new PlayerRailJumpParameters());

    /// <summary>ステージ2のレール飛び移り設定を取得します。</summary>
    public PlayerRailTransferParameters TransferParameters =>
        m_transferParameters ?? (m_transferParameters = new PlayerRailTransferParameters());
}
