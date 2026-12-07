using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>Timeline Previewの入力を保持し、複数トラックの振動を合成します。</summary>
    [InitializeOnLoad]
    internal static class ControllerRumbleTimelinePreview
    {
        // 評価が途絶えた場合、古い振動を保持しないための猶予時間（秒）。
        private const double SAMPLE_TIMEOUT = 0.25;

        private sealed class TrackSubmission
        {
            internal PlayableGraph Graph { get; set; }
            internal double UpdatedAt { get; set; }
            internal List<ControllerRumbleTimelineSample> Samples { get; } = new List<ControllerRumbleTimelineSample>();
        }

        private static readonly Dictionary<object, TrackSubmission> m_submissions = new Dictionary<object, TrackSubmission>();
        private static readonly List<object> m_expiredOwners = new List<object>();
        private static readonly ControllerRumbleMixer m_mixer = new ControllerRumbleMixer();
        private static PlayableDirector m_masterDirector;
        private static PlayableDirector m_inspectedDirector;

        static ControllerRumbleTimelinePreview()
        {
            // RuntimeはEditorアセンブリを直接参照しません。
            ControllerRumblePreviewBridge.CanPreview = CanPreview;
            ControllerRumblePreviewBridge.GetListener = () => ControllerRumblePreviewSettings.Listener;
            ControllerRumblePreviewBridge.Submit = Submit;
            ControllerRumblePreviewBridge.Remove = Remove;
        }

        /// <summary>TimelineウィンドウでPreview再生が有効かを確認します。</summary>
        internal static bool IsPlaying()
        {
            if (!ControllerRumblePreviewSettings.Enabled || !ControllerRumblePreview.CanOutput ||
                TimelineEditor.GetWindow() == null || !AnimationMode.InAnimationMode())
            {
                Clear();
                return false;
            }
            PlayableDirector master = TimelineEditor.masterDirector;
            PlayableDirector inspected = TimelineEditor.inspectedDirector;
            if (master == null || inspected == null || master.state != PlayState.Playing ||
                !(master.playableAsset is TimelineAsset asset) || !asset.editorSettings.scenePreview)
            {
                Clear();
                return false;
            }
            // 別のTimelineに切り替えた際に古い入力を持ち越さないようにします。
            if (master != m_masterDirector || inspected != m_inspectedDirector)
            {
                Clear();
                m_masterDirector = master;
                m_inspectedDirector = inspected;
            }
            return true;
        }

        private static bool CanPreview(PlayableGraph graph) => IsPlaying() && IsCurrentGraph(graph);

        private static bool IsCurrentGraph(PlayableGraph graph)
        {
            if (!graph.IsValid()) return false;
            return (m_masterDirector != null && graph.Equals(m_masterDirector.playableGraph)) ||
                (m_inspectedDirector != null && graph.Equals(m_inspectedDirector.playableGraph));
        }

        /// <summary>現在のトラック評価をコピーして保持します。</summary>
        private static void Submit(object owner, PlayableGraph graph, IReadOnlyList<ControllerRumbleTimelineSample> samples)
        {
            if (!CanPreview(graph) || samples.Count == 0)
            {
                Remove(owner);
                return;
            }
            if (!m_submissions.TryGetValue(owner, out TrackSubmission submission))
            {
                submission = new TrackSubmission();
                m_submissions.Add(owner, submission);
            }
            submission.Graph = graph;
            submission.UpdatedAt = EditorApplication.timeSinceStartup;
            submission.Samples.Clear();
            for (int i = 0; i < samples.Count; ++i) submission.Samples.Add(samples[i]);
        }

        private static void Remove(object owner) => m_submissions.Remove(owner);

        /// <summary>有効な全トラックをRuntimeと同じルールで合成します。</summary>
        internal static bool TryGetOutput(out Vector2 motors)
        {
            motors = Vector2.zero;
            if (!IsPlaying()) return false;

            double now = EditorApplication.timeSinceStartup;
            m_mixer.Begin(ControllerRumblePreviewSettings.BlendMode);
            m_expiredOwners.Clear();
            foreach (KeyValuePair<object, TrackSubmission> entry in m_submissions)
            {
                TrackSubmission submission = entry.Value;
                if (!IsCurrentGraph(submission.Graph) || now - submission.UpdatedAt > SAMPLE_TIMEOUT)
                {
                    m_expiredOwners.Add(entry.Key);
                    continue;
                }
                foreach (ControllerRumbleTimelineSample sample in submission.Samples)
                    m_mixer.Add(sample.Motors, sample.Priority);
            }
            foreach (object owner in m_expiredOwners) m_submissions.Remove(owner);
            m_expiredOwners.Clear();
            motors = m_mixer.GetOutput(ControllerRumblePreviewSettings.Strength);
            // 無振動区間でもTimelineが再生中ならInspectorテストより優先します。
            return true;
        }

        /// <summary>すべてのPreview入力を破棄します。</summary>
        internal static void Clear()
        {
            m_submissions.Clear();
            m_expiredOwners.Clear();
            m_masterDirector = null;
            m_inspectedDirector = null;
        }
    }
}
