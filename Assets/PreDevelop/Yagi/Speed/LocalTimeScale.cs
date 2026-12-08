using System;
using UnityEngine;

/// <summary>オブジェクトごとの時間倍率と変更通知を保持します。</summary>
public sealed class LocalTimeScale
{
    private float m_timeScale = 1.0f;
    private LocalTimeScaleLayer m_timeScaleLayer;

    public event Action<float> OnValueChange;
    public event Action<int> onChangeTimeScaleLayer;
    public float TimeScale => m_timeScale;
    public LocalTimeScaleLayer TimeScaleLayer => m_timeScaleLayer;

    /// <summary>対象レイヤーとその変更通知を設定します。</summary>
    public void Initialize(LocalTimeScaleLayer timeScaleLayer)
    {
        if (m_timeScaleLayer != null)
            m_timeScaleLayer.onChange -= HandleLayerChanged;
        m_timeScaleLayer = timeScaleLayer;
        if (m_timeScaleLayer != null)
            m_timeScaleLayer.onChange += HandleLayerChanged;
        else
            Debug.LogError("LocalTimeScaleLayer が設定されていません。");
    }

    /// <summary>時間倍率を変更します。</summary>
    public void SetTimeScale(float timeScale)
    {
        float nextScale = Mathf.Max(0.0f, timeScale);
        if (Mathf.Approximately(m_timeScale, nextScale)) return;
        m_timeScale = nextScale;
        OnValueChange?.Invoke(nextScale);
    }

    /// <summary>レイヤー変更を通知します。</summary>
    private void HandleLayerChanged(int mask) => onChangeTimeScaleLayer?.Invoke(mask);
}
