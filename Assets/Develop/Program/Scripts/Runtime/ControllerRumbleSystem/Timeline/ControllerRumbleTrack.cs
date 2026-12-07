using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace ControllerRumbleSystem
{
    /// <summary>Timeline上の振動クリップを管理します。Bindingは不要です。</summary>
    [TrackColor(0.30f, 0.66f, 0.83f)]
    [TrackClipType(typeof(ControllerRumbleClip))]
    public sealed class ControllerRumbleTrack : TrackAsset
    {
        /// <summary>トラックの振動ミキサーを生成します。</summary>
        public override Playable CreateTrackMixer(PlayableGraph graph, GameObject go, int inputCount)
        {
            return ScriptPlayable<ControllerRumbleMixerBehaviour>.Create(graph, inputCount);
        }
    }
}
