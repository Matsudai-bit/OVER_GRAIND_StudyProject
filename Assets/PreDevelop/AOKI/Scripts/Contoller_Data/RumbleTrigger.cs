using UnityEngine;

/// <summary>
/// コードを書かずにオブジェクトの有効化やUnityEventから振動を再生するためのコンポーネント。
/// 爆発エフェクトのPrefabやUIボタンなどにアタッチして使用します。
/// </summary>
public class RumbleTrigger : MonoBehaviour
{
    [Header("振動設定")]
    [SerializeField] private GamepadRumbleAsset m_rumbleAsset;

    [Header("自動再生・停止オプション")]
    [Tooltip("有効化（生成）された瞬間に自動で振動を開始するか")]
    [SerializeField] private bool m_playOnEnable = true;

    [Tooltip("無効化（破棄）された瞬間にこの振動を停止するか（ループ振動に有効）")]
    [SerializeField] private bool m_stopOnDisable = true;

    private RumbleHandle m_currentHandle;

    private void OnEnable()
    {
        if (m_playOnEnable)
        {
            Play();
        }
    }

    private void OnDisable()
    {
        if (m_stopOnDisable)
        {
            Stop();
        }
    }

    /// <summary>
    /// 振動を開始します。ボタンのOnClickやAnimationEventなどからも呼び出せます。
    /// </summary>
    public void Play()
    {
        if (m_rumbleAsset == null) return;

        // すでに再生中のものがあれば一度止めてから再生
        Stop();
        m_currentHandle = RumbleManager.Play(m_rumbleAsset);
    }

    /// <summary>
    /// このトリガーで開始した振動を停止します。
    /// </summary>
    public void Stop()
    {
        m_currentHandle.Stop();
        m_currentHandle = default;
    }
}