using System;
using UnityEngine;

/// <summary>隣接レールへの飛び移りと候補判定の調整値です。</summary>
[Serializable]
public sealed class PlayerRailTransferParameters
{
    [SerializeField, Range(0.01f, 1f)] private float m_horizontalInputThreshold = 0.35f;
    [SerializeField, Min(0.1f)] private float m_searchDistance = 8f;
    [SerializeField, Min(0f)] private float m_maxHeightDifference = 2f;
    [SerializeField, Range(0f, 1f)] private float m_minParallelDot = 0.75f;
    [SerializeField, Range(4, 64)] private int m_sampleCount = 32;
    [SerializeField, Min(0.01f)] private float m_transferDuration = 0.3f;
    [SerializeField, Min(0f)] private float m_cooldown = 0.5f;
    [SerializeField, Min(0f)] private float m_jumpHeight = 1.2f;
    [SerializeField] private LayerMask m_obstacleLayers = (1 << 3) | (1 << 7);

    /// <summary>左右入力とみなす最小値を取得します。</summary>
    public float HorizontalInputThreshold => Mathf.Clamp(m_horizontalInputThreshold, 0.01f, 1f);
    /// <summary>候補レールの最大水平距離を取得します。</summary>
    public float SearchDistance => Mathf.Max(0.1f, m_searchDistance);
    /// <summary>候補レールとの最大高低差を取得します。</summary>
    public float MaxHeightDifference => Mathf.Max(0f, m_maxHeightDifference);
    /// <summary>進行方向の平行度を取得します。</summary>
    public float MinParallelDot => Mathf.Clamp01(m_minParallelDot);
    /// <summary>候補レールの形状を確認する分割数を取得します。</summary>
    public int SampleCount => Mathf.Clamp(m_sampleCount, 4, 64);
    /// <summary>飛び移りに要する秒数を取得します。</summary>
    public float TransferDuration => Mathf.Max(0.01f, m_transferDuration);
    /// <summary>飛び移り開始から次の飛び移りまでの待機時間を取得します。</summary>
    public float Cooldown => Mathf.Max(0f, m_cooldown);
    /// <summary>移動中の最高ジャンプ高度を取得します。</summary>
    public float JumpHeight => Mathf.Max(0f, m_jumpHeight);
    /// <summary>飛び移り経路上の障害物レイヤーを取得します。</summary>
    public LayerMask ObstacleLayers => m_obstacleLayers;
}
