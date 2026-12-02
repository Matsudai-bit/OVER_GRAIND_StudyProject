using System;

/// <summary>
/// 振動の識別ID。プロジェクトの演出に合わせて追加してください。
/// </summary>
public enum RumbleID
{
    None = 0,
}

/// <summary>
/// 振動のカテゴリ（ポーズ除外やカテゴリ別強度に使用）。
/// </summary>
public enum RumbleCategory
{
    InGame,
    System,
}

/// <summary>
/// 再生中の振動を個別に制御するためのハンドル（AudioPlayHandle 相当）。
/// </summary>
public sealed class RumblePlayHandle
{
    private RumbleNode m_node;

    /// <summary>現在もこのハンドルが再生中かどうか。</summary>
    public bool IsPlaying => m_node != null && m_node.IsActive;

    internal RumblePlayHandle(RumbleNode node)
    {
        m_node = node;
    }

    /// <summary>この振動を停止します。</summary>
    public void Stop()
    {
        if (m_node == null) return;
        m_node.StopAndReturnToPool();
    }

    /// <summary>再生中の強度倍率（0　1）を動的に変更します。</summary>
    public void SetStrengthMultiplier(float multiplier)
    {
        if (m_node == null) return;
        m_node.SetStrengthMultiplier(multiplier);
    }

    /// <summary>ノード終了時にマネージャから呼ばれ、再利用されたノードを誤操作しないように切り離します。</summary>
    internal void NotifyFinished()
    {
        m_node = null;
    }
}