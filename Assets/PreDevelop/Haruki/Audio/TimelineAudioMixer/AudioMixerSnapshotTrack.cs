using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.Playables;
using UnityEngine.Timeline;

/// <summary>
/// AudioMixer のスナップショットを制御するためのカスタムトラックです。
/// </summary>
[TrackColor(0.9f, 0.5f, 0.1f)]
[TrackClipType(typeof(AudioMixerSnapshotClip))]
[TrackBindingType(typeof(AudioMixer))]
public class AudioMixerSnapshotTrack : TrackAsset
{
    // 未設定時に表示するデフォルトのクリップ名
    private const string DEFAULT_CLIP_NAME = "SnapshotClip";

    /// <summary>
    /// トラック全体のブレンド処理を行うミキサーを生成します。
    /// </summary>
    /// <param name="graph">PlayableGraph。</param>
    /// <param name="go">PlayableDirector がアタッチされた GameObject。</param>
    /// <param name="inputCount">トラック上のクリップ数。</param>
    /// <returns>生成されたミキサーの Playable。</returns>
    public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
    {
        return ScriptPlayable<AudioMixerSnapshotMixerBehaviour>.Create(graph, inputCount);
    }

    /// <summary>
    /// トラック上のクリップ情報を収集し、設定されたスナップショット名をクリップ表示名に反映します。
    /// </summary>
    /// <param name="director">再生対象の PlayableDirector。</param>
    /// <param name="driver">プロパティ収集用のドライバー。</param>
    public override void GatherProperties(PlayableDirector director, IPropertyCollector driver)
    {
        // トラック上のすべてのクリップを走査して表示名を更新
        foreach (TimelineClip clip in GetClips())
        {
            AudioMixerSnapshotClip snapshotClip = clip.asset as AudioMixerSnapshotClip;
            if (snapshotClip != null)
            {
                // スナップショットが設定されていればその名前を、未設定ならデフォルト名をクリップ名にする
                clip.displayName = snapshotClip.Snapshot != null
                    ? snapshotClip.Snapshot.name
                    : DEFAULT_CLIP_NAME;
            }
        }

        base.GatherProperties(director, driver);
    }
}