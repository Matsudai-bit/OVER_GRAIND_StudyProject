using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Playables;

namespace ControllerRumbleSystem
{
    /// <summary>Timelineの振動を評価し、再生環境に応じて出力先を切り替えます。</summary>
    public sealed class ControllerRumbleMixerBehaviour : PlayableBehaviour
    {
        // 評価用リストとRuntimeの提出先
        private readonly List<ControllerRumbleTimelineSample> m_samples = new List<ControllerRumbleTimelineSample>();
        private ControllerRumbleManager m_manager;

        /// <summary>現在のクリップの出力を評価します。</summary>
        public override void ProcessFrame(Playable playable, FrameData info, object playerData)
        {
#if UNITY_EDITOR
            if (!Application.isPlaying)
            {
                ProcessPreview(playable, info);
                return;
            }
#endif
            // Runtimeでは手動Evaluateや停止状態を除外します。
            if (!Application.isPlaying || info.evaluationType != FrameData.EvaluationType.Playback ||
                info.effectivePlayState != PlayState.Playing)
            {
                ClearSubmission();
                return;
            }
            ControllerRumbleManager manager = ControllerRumbleManager.Instance;
            if (manager != m_manager)
            {
                ClearSubmission();
                m_manager = manager;
            }
            if (m_manager == null) return;
            EvaluateSamples(playable, info, m_manager.Listener);
            m_manager.SubmitTimeline(this, m_samples);
        }

#if UNITY_EDITOR
        /// <summary>Editorの再生状態を基準にPreviewの評価を行います。</summary>
        private void ProcessPreview(Playable playable, FrameData info)
        {
            PlayableGraph graph = playable.GetGraph();
            // Editorは再生中にもEvaluateとして評価する場合があるため、Directorの状態で判定します。
            if (ControllerRumblePreviewBridge.CanPreview?.Invoke(graph) != true)
            {
                ClearSubmission();
                return;
            }
            EvaluateSamples(playable, info, ControllerRumblePreviewBridge.GetListener?.Invoke());
            // Editor側はこのリストをコピーして保持します。
            ControllerRumblePreviewBridge.Submit?.Invoke(this, graph, m_samples);
        }
#endif

        /// <summary>Runtime・Editor共通のクリップ評価を行います。</summary>
        private void EvaluateSamples(Playable playable, FrameData info, Transform listener)
        {
            m_samples.Clear();
            for (int i = 0; i < playable.GetInputCount(); ++i)
            {
                float weight = playable.GetInputWeight(i) * info.effectiveWeight;
                if (weight <= 0f) continue;
                Playable input = playable.GetInput(i);
                if (!input.IsValid()) continue;
                ScriptPlayable<ControllerRumbleBehaviour> clip = (ScriptPlayable<ControllerRumbleBehaviour>)input;
                if (clip.GetBehaviour().TryEvaluate(input.GetTime(), input.GetDuration(), weight,
                    listener, out ControllerRumbleTimelineSample sample))
                    m_samples.Add(sample);
            }
        }

        /// <summary>トラック停止時に入力を取り下げます。</summary>
        public override void OnBehaviourPause(Playable playable, FrameData info)
        {
#if UNITY_EDITOR
            // 手動評価中の一時的なPause通知と、実際のPreview停止を区別します。
            if (!Application.isPlaying && ControllerRumblePreviewBridge.CanPreview?.Invoke(playable.GetGraph()) == true)
                return;
#endif
            ClearSubmission();
        }

        /// <summary>グラフ停止時に入力を取り下げます。</summary>
        public override void OnGraphStop(Playable playable) => ClearSubmission();

        /// <summary>グラフ破棄時に入力を取り下げます。</summary>
        public override void OnPlayableDestroy(Playable playable) => ClearSubmission();

        private void ClearSubmission()
        {
            if (m_manager != null) m_manager.RemoveTimeline(this);
#if UNITY_EDITOR
            if (!Application.isPlaying) ControllerRumblePreviewBridge.Remove?.Invoke(this);
#endif
            m_samples.Clear();
            m_manager = null;
        }
    }
}
