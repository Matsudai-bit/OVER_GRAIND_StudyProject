using System;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Playables;
using UnityEngine.Timeline;

/// <summary>
/// Timeline 上でオーディオミキサーのスナップショットを指定するクリップです。
/// </summary>
[Serializable]
public class AudioMixerSnapshotClip : PlayableAsset, ITimelineClipAsset
{
    // このクリップで適用するスナップショット
    [SerializeField]
    private AudioMixerSnapshot m_snapshot;

    /// <summary>
    /// 設定されているスナップショットを取得します。
    /// </summary>
    public AudioMixerSnapshot Snapshot => m_snapshot;

    /// <summary>
    /// クリップがサポートする機能フラグを取得します。
    /// </summary>
    public ClipCaps clipCaps => ClipCaps.Blending;

    /// <summary>
    /// クリップに対応する Playable を生成します。
    /// </summary>
    /// <param name="graph">PlayableGraph。</param>
    /// <param name="owner">オーナーの GameObject。</param>
    /// <returns>生成された Playable。</returns>
    public override Playable CreatePlayable(PlayableGraph graph, GameObject owner)
    {
        // Playable を生成して Behaviour にスナップショットを渡す
        var playable = ScriptPlayable<AudioMixerSnapshotBehaviour>.Create(graph);
        AudioMixerSnapshotBehaviour behaviour = playable.GetBehaviour();
        behaviour.SetSnapshot(m_snapshot);

        return playable;
    }
}