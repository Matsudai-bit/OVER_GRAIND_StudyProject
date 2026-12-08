using System;

/// <summary>個別時間、経過時計、アニメーション倍率をまとめます。</summary>
[Serializable]
public sealed class LocalTimeScaleHandle : IDisposable
{
    private readonly LocalTimeScale m_baseTimeScale = new();
    private LocalClock m_localClock;
    private float m_animationTimeScale = 1.0f;

    public Action<float> onChangeBaseTimeScale;
    public Action<float> onChangeAnimationTimeScale;

    public float CurrentTimeScale => m_baseTimeScale.TimeScale * m_animationTimeScale;
    public LocalClock LocalClock => m_localClock;

    /// <summary>レイヤー、時計、変更通知を初期化します。</summary>
    public void Initialize(LocalTimeScaleLayer timeScaleLayer)
    {
        m_baseTimeScale.Initialize(timeScaleLayer);
        m_baseTimeScale.OnValueChange -= HandleBaseTimeScaleChanged;
        m_baseTimeScale.OnValueChange += HandleBaseTimeScaleChanged;
        m_localClock = new LocalClock(m_baseTimeScale);
        if (LocalTimeScaleManager.Instance != null)
            LocalTimeScaleManager.Instance.Registry(m_baseTimeScale);
    }

    /// <summary>時計を進めます。</summary>
    public void Update() => m_localClock?.Update();

    /// <summary>アニメーション用倍率を設定します。</summary>
    public void SetAnimationTimeScale(float timeScale)
    {
        m_animationTimeScale = timeScale;
        onChangeAnimationTimeScale?.Invoke(CurrentTimeScale);
    }

    /// <summary>ベース倍率の変更を通知します。</summary>
    private void HandleBaseTimeScaleChanged(float baseTimeScale)
    {
        onChangeBaseTimeScale?.Invoke(baseTimeScale);
        onChangeAnimationTimeScale?.Invoke(CurrentTimeScale);
    }

    /// <summary>時間倍率の登録と購読を解除します。</summary>
    public void Dispose()
    {
        if (LocalTimeScaleManager.Instance != null)
            LocalTimeScaleManager.Instance.Remove(m_baseTimeScale);
        m_baseTimeScale.OnValueChange -= HandleBaseTimeScaleChanged;
    }
}
