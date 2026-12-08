using System;
using UnityEngine;

/// <summary>個別時間倍率を受け取る対象レイヤーをビットマスクで表します。</summary>
public sealed class LocalTimeScaleLayer : MonoBehaviour
{
    [SerializeField] private int m_timeScaleLayerMask;

    public event Action<int> onChange;
    public int TimeScaleLayerMask => m_timeScaleLayerMask;

    /// <summary>対象のビットマスクを変更します。</summary>
    public void SetBitMask(int maskBit)
    {
        if (m_timeScaleLayerMask == maskBit) return;
        m_timeScaleLayerMask = maskBit;
        onChange?.Invoke(maskBit);
    }

    /// <summary>指定ビットが含まれるか確認します。</summary>
    public bool HasType(int bitIndex) =>
        bitIndex >= 0 && bitIndex < 32 && (m_timeScaleLayerMask & (1 << bitIndex)) != 0;
}
