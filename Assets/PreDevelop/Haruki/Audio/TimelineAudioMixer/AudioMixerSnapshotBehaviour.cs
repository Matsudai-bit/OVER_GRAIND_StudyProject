using System;
using UnityEngine.Audio;
using UnityEngine.Playables;

/// <summary>
/// オーディオミキサーのスナップショット情報を保持する PlayableBehaviour です。
/// </summary>
[Serializable]
public class AudioMixerSnapshotBehaviour : PlayableBehaviour
{
    // 適用するオーディオミキサーのスナップショット
    private AudioMixerSnapshot m_snapshot;

    /// <summary>
    /// 設定されているスナップショットを取得します。
    /// </summary>
    public AudioMixerSnapshot Snapshot => m_snapshot;

    /// <summary>
    /// 適用するスナップショットを設定します。
    /// </summary>
    /// <param name="snapshot">設定するスナップショット。</param>
    public void SetSnapshot(AudioMixerSnapshot snapshot)
    {
        m_snapshot = snapshot;
    }
}