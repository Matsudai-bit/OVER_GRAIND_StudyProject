using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>レイヤー別の時間倍率と一時的な全体スローモーションを管理します。</summary>
public sealed class LocalTimeScaleManager : SingletonMonoBehaviour<LocalTimeScaleManager>
{
    private readonly Dictionary<LocalTimeScaleLayer, float> m_layerScales = new();
    private readonly List<LocalTimeScale> m_registeredScales = new();
    private readonly Dictionary<LocalTimeScale, Action<int>> m_layerHandlers = new();
    private float m_originalTimeScale;
    private float m_originalFixedDeltaTime;
    private float m_requestedSlowScale = 1.0f;
    private bool m_isGlobalSlowMotionActive;

    /// <summary>全体スローモーションが有効か取得します。</summary>
    public bool IsGlobalSlowMotionActive => m_isGlobalSlowMotionActive;

    /// <summary>個別の時間倍率を登録し、現在のレイヤー設定を適用します。</summary>
    public void Registry(LocalTimeScale localTimeScale)
    {
        if (localTimeScale == null || m_registeredScales.Contains(localTimeScale)) return;
        m_registeredScales.Add(localTimeScale);
        Action<int> handler = mask => ApplyScale(localTimeScale, mask);
        m_layerHandlers.Add(localTimeScale, handler);
        localTimeScale.onChangeTimeScaleLayer += handler;
        if (localTimeScale.TimeScaleLayer != null)
            ApplyScale(localTimeScale, localTimeScale.TimeScaleLayer.TimeScaleLayerMask);
    }

    /// <summary>個別の時間倍率を登録解除します。</summary>
    public void Remove(LocalTimeScale localTimeScale)
    {
        m_registeredScales.Remove(localTimeScale);
        if (localTimeScale != null && m_layerHandlers.TryGetValue(localTimeScale, out Action<int> handler))
        {
            localTimeScale.onChangeTimeScaleLayer -= handler;
            m_layerHandlers.Remove(localTimeScale);
        }
    }

    /// <summary>対象レイヤーの倍率を設定します。</summary>
    public void SetTimeScale(LocalTimeScaleLayer layer, float timeScale)
    {
        if (layer == null) return;
        m_layerScales[layer] = Mathf.Max(0.0f, timeScale);
        foreach (LocalTimeScale localScale in m_registeredScales)
            if (localScale?.TimeScaleLayer != null)
                ApplyScale(localScale, localScale.TimeScaleLayer.TimeScaleLayerMask);
    }

    /// <summary>ゲーム全体に一時的な時間倍率を適用します。</summary>
    public void BeginGlobalSlowMotion(float scale)
    {
        if (!m_isGlobalSlowMotionActive)
        {
            m_originalTimeScale = Time.timeScale;
            m_originalFixedDeltaTime = Time.fixedDeltaTime;
            m_isGlobalSlowMotionActive = true;
        }
        float appliedScale = Mathf.Clamp(scale, 0.01f, 1.0f);
        m_requestedSlowScale = appliedScale;
        ApplyGlobalSlowMotion();
    }

    /// <summary>一時的な全体時間倍率を開始前の値へ戻します。</summary>
    public void EndGlobalSlowMotion()
    {
        if (!m_isGlobalSlowMotionActive) return;
        Time.timeScale = m_originalTimeScale;
        Time.fixedDeltaTime = m_originalFixedDeltaTime;
        m_isGlobalSlowMotionActive = false;
    }

    /// <summary>他の演出が時間倍率を書き換えた場合も、離脱中の倍率を維持します。</summary>
    private void LateUpdate()
    {
        // ポーズ中の Time.timeScale == 0 は維持します。
        if (m_isGlobalSlowMotionActive && Time.timeScale > 0.0f &&
            !Mathf.Approximately(Time.timeScale, m_originalTimeScale * m_requestedSlowScale))
            ApplyGlobalSlowMotion();
    }

    /// <summary>現在の全体スローモーション倍率を再適用します。</summary>
    private void ApplyGlobalSlowMotion()
    {
        Time.timeScale = m_originalTimeScale * m_requestedSlowScale;
        Time.fixedDeltaTime = m_originalFixedDeltaTime * m_requestedSlowScale;
    }

    /// <summary>マスクに一致するレイヤーの倍率を掛け合わせます。</summary>
    private void ApplyScale(LocalTimeScale localScale, int mask)
    {
        float result = 1.0f;
        foreach (KeyValuePair<LocalTimeScaleLayer, float> entry in m_layerScales)
            if (entry.Key != null && (entry.Key.TimeScaleLayerMask & mask) != 0)
                result *= entry.Value;
        localScale.SetTimeScale(result);
    }

    /// <summary>破棄時にも全体時間倍率を復帰します。</summary>
    private void OnDestroy() => EndGlobalSlowMotion();
}
