using UnityEditor;
using UnityEditor.Timeline;
using UnityEngine;
using UnityEngine.Playables;
using UnityEngine.Timeline;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>
    /// Timelineウィンドウの再生ヘッド・フレームレート・クリップ長と振動クリップの同期情報を管理します。
    /// </summary>
    internal static class ControllerRumbleTimelineSync
    {
        // Timeline未接続時やフレームレート未取得時の既定フレームレート（60fps）です。
        internal const float DEFAULT_FRAME_RATE = 60.0f;
        // 最小の周期時間（秒）です。
        private const float MIN_DURATION = 0.001f;

        /// <summary>
        /// クリップ1周期とTimeline再生ヘッドの同期状態を保持する構造体です。
        /// </summary>
        internal readonly struct SyncContext
        {
            /// <summary>Timeline上のクリップと紐付いているかどうかを取得します。</summary>
            internal bool HasTimelineClip { get; }

            /// <summary>再生ヘッドがクリップの再生範囲内にあるかどうかを取得します。</summary>
            internal bool IsPlayheadInsideClip { get; }

            /// <summary>基準フレームレート（標準60fps）を取得します。</summary>
            internal float FrameRate { get; }

            /// <summary>Timeline上でのクリップ開始時刻（秒）を取得します。</summary>
            internal double ClipStartTime { get; }

            /// <summary>Timeline上でのクリップ全体の長さ（秒）を取得します。</summary>
            internal double ClipDuration { get; }

            /// <summary>波形1周期の実効長さ（秒）を取得します。</summary>
            internal float CycleDuration { get; }

            /// <summary>クリップ開始位置からのローカル経過時間（秒）を取得します。</summary>
            internal double LocalTime { get; }

            /// <summary>現在の1周期内における正規化進行度（0～1）を取得します。</summary>
            internal float CycleProgress { get; }

            /// <summary>1周期の総フレーム数を取得します。</summary>
            internal float TotalCycleFrames => CycleDuration * FrameRate;

            /// <summary>現在の1周期内フレーム位置を取得します。</summary>
            internal float CurrentCycleFrame => CycleProgress * TotalCycleFrames;

            /// <summary>紐付いているPlayableDirectorを取得します。</summary>
            internal PlayableDirector Director { get; }

            /// <summary>紐付いているTimelineClipを取得します。</summary>
            internal TimelineClip TimelineClip { get; }

            internal SyncContext(
                bool hasTimelineClip,
                bool isPlayheadInsideClip,
                float frameRate,
                double clipStartTime,
                double clipDuration,
                float cycleDuration,
                double localTime,
                float cycleProgress,
                PlayableDirector director,
                TimelineClip timelineClip)
            {
                HasTimelineClip = hasTimelineClip;
                IsPlayheadInsideClip = isPlayheadInsideClip;
                FrameRate = frameRate > 0f ? frameRate : DEFAULT_FRAME_RATE;
                ClipStartTime = clipStartTime;
                ClipDuration = clipDuration;
                CycleDuration = Mathf.Max(MIN_DURATION, cycleDuration);
                LocalTime = localTime;
                CycleProgress = Mathf.Clamp01(cycleProgress);
                Director = director;
                TimelineClip = timelineClip;
            }
        }

        /// <summary>
        /// プリセット編集時など、Timeline外の単体周期用の同期コンテキストを生成します。
        /// </summary>
        /// <param name="cycleDuration">1周期の秒数。</param>
        /// <returns>60fps基準の同期コンテキスト。</returns>
        internal static SyncContext CreateStandaloneContext(float cycleDuration)
        {
            return new SyncContext(
                false,
                false,
                DEFAULT_FRAME_RATE,
                0.0,
                cycleDuration,
                Mathf.Max(MIN_DURATION, cycleDuration),
                0.0,
                0f,
                null,
                null);
        }

        /// <summary>
        /// 指定したControllerRumbleClipに対応する現在のTimeline同期コンテキストを取得します。
        /// </summary>
        /// <param name="targetClip">検査対象のクリップアセット。</param>
        /// <returns>現在のTimeline再生ヘッドとFPSを反映した同期コンテキスト。</returns>
        internal static SyncContext GetContext(ControllerRumbleClip targetClip)
        {
            if (targetClip == null)
            {
                return CreateStandaloneContext(0.2f);
            }

            float fallbackCycle = Mathf.Max(MIN_DURATION, targetClip.CycleDuration);
            PlayableDirector director = TimelineEditor.inspectedDirector ?? TimelineEditor.masterDirector;
            TimelineAsset timelineAsset = TimelineEditor.inspectedAsset;
            if (timelineAsset == null && director != null)
            {
                timelineAsset = director.playableAsset as TimelineAsset;
            }

            float frameRate = DEFAULT_FRAME_RATE;
            if (timelineAsset != null && timelineAsset.editorSettings.frameRate > 0.0)
            {
                frameRate = (float)timelineAsset.editorSettings.frameRate;
            }

            if (!TryFindTimelineClip(targetClip, timelineAsset, out TimelineClip foundClip))
            {
                return new SyncContext(
                    false,
                    false,
                    frameRate,
                    0.0,
                    fallbackCycle,
                    fallbackCycle,
                    0.0,
                    0f,
                    director,
                    null);
            }

            double clipStart = foundClip.start;
            double clipDuration = System.Math.Max((double)MIN_DURATION, foundClip.duration);
            bool stretchOrAutoSync = targetClip.TimeMode == ControllerRumbleClipTimeMode.STRETCH_TO_CLIP ||
                targetClip.AutoSyncDurationWithClip;
            float effectiveCycle = stretchOrAutoSync ? (float)clipDuration : fallbackCycle;

            if (director == null)
            {
                return new SyncContext(
                    true,
                    false,
                    frameRate,
                    clipStart,
                    clipDuration,
                    effectiveCycle,
                    0.0,
                    0f,
                    null,
                    foundClip);
            }

            double localTime = director.time - clipStart;
            bool isInside = localTime >= -0.0001 && localTime <= clipDuration + 0.0001;
            double clampedLocal = System.Math.Max(0.0, System.Math.Min(clipDuration, localTime));

            float cycleProgress;
            if (stretchOrAutoSync)
            {
                cycleProgress = Mathf.Clamp01((float)(clampedLocal / clipDuration));
            }
            else if (targetClip.TimeMode == ControllerRumbleClipTimeMode.REPEAT_BY_DURATION)
            {
                if (clampedLocal > 0.0 && System.Math.Abs(clampedLocal - clipDuration) < 0.0001)
                {
                    cycleProgress = 1f;
                }
                else
                {
                    cycleProgress = Mathf.Repeat((float)clampedLocal, effectiveCycle) / effectiveCycle;
                }
            }
            else
            {
                cycleProgress = Mathf.Clamp01((float)(clampedLocal / effectiveCycle));
                if (localTime > effectiveCycle + 0.0001)
                {
                    isInside = false;
                }
            }

            return new SyncContext(
                true,
                isInside,
                frameRate,
                clipStart,
                clipDuration,
                effectiveCycle,
                localTime,
                cycleProgress,
                director,
                foundClip);
        }

        /// <summary>
        /// Timeline上のクリップ配置長（秒）を新しい値へ変更し、Timelineウィンドウを更新します。
        /// </summary>
        /// <param name="context">現在の同期コンテキスト。</param>
        /// <param name="newDurationSeconds">設定する新しいクリップ長（秒）。</param>
        internal static void SetTimelineClipDuration(SyncContext context, float newDurationSeconds)
        {
            if (!context.HasTimelineClip || context.TimelineClip == null)
            {
                return;
            }

            double safeDuration = System.Math.Max((double)MIN_DURATION, newDurationSeconds);
            if (System.Math.Abs(context.TimelineClip.duration - safeDuration) <= 0.0001)
            {
                return;
            }

            TimelineAsset timelineAsset = TimelineEditor.inspectedAsset;
            if (timelineAsset != null)
            {
                Undo.RecordObject(timelineAsset, "Change Rumble Clip Duration");
            }
            context.TimelineClip.duration = safeDuration;
            TimelineEditor.Refresh(RefreshReason.ContentsModified | RefreshReason.WindowNeedsRedraw);
        }

        /// <summary>
        /// Timelineの再生ヘッドをクリップ周期内の指定正規化位置（0～1）へ移動させます。
        /// </summary>
        /// <param name="context">現在の同期コンテキスト。</param>
        /// <param name="normalizedProgress">移動先の周期内正規化位置（0～1）。</param>
        /// <param name="snapToFrame">フレーム単位にスナップするかどうか。</param>
        internal static void SeekTimelineToProgress(SyncContext context, float normalizedProgress, bool snapToFrame)
        {
            if (!context.HasTimelineClip || context.Director == null)
            {
                return;
            }

            normalizedProgress = Mathf.Clamp01(normalizedProgress);
            if (snapToFrame)
            {
                normalizedProgress = SnapNormalizedToFrame(normalizedProgress, context.TotalCycleFrames);
            }

            double cycleOffset = 0.0;
            if (context.LocalTime >= 0.0 && context.LocalTime <= context.ClipDuration && context.CycleDuration > MIN_DURATION)
            {
                int currentLoopIndex = Mathf.FloorToInt((float)(context.LocalTime / context.CycleDuration));
                double loopBase = currentLoopIndex * (double)context.CycleDuration;
                if (loopBase < context.ClipDuration - 0.0001)
                {
                    cycleOffset = loopBase;
                }
            }

            double targetLocalTime = cycleOffset + (normalizedProgress * context.CycleDuration);
            targetLocalTime = System.Math.Max(0.0, System.Math.Min(context.ClipDuration, targetLocalTime));
            context.Director.time = context.ClipStartTime + targetLocalTime;
            context.Director.Evaluate();
            TimelineEditor.Refresh(RefreshReason.WindowNeedsRedraw);
        }

        /// <summary>
        /// 正規化位置（0～1）を最も近い整数フレーム位置にスナップします。
        /// </summary>
        /// <param name="normalizedTime">正規化位置（0～1）。</param>
        /// <param name="totalFrames">対象区間の総フレーム数。</param>
        /// <returns>フレーム単位にスナップされた正規化位置（0～1）。</returns>
        internal static float SnapNormalizedToFrame(float normalizedTime, float totalFrames)
        {
            if (totalFrames <= 0.001f)
            {
                return Mathf.Clamp01(normalizedTime);
            }
            float frame = Mathf.Round(Mathf.Clamp01(normalizedTime) * totalFrames);
            return Mathf.Clamp01(frame / totalFrames);
        }

        /// <summary>
        /// 全体の周期進行度からモーター稼働ウィンドウ（startTime～endTime）内のローカル進行度へ変換します。
        /// </summary>
        /// <param name="cycleProgress">全体周期の進行度（0～1）。</param>
        /// <param name="startTime">モーター稼働開始位置（0～1）。</param>
        /// <param name="endTime">モーター稼働終了位置（0～1）。</param>
        /// <param name="localProgress">変換後のモーター内進行度（0～1）。</param>
        /// <returns>
        /// true：再生位置がモーターの稼働時間範囲内にあります。
        /// false：再生位置がモーターの稼働時間範囲外です。
        /// </returns>
        internal static bool TryGetMotorLocalProgress(
            float cycleProgress,
            float startTime,
            float endTime,
            out float localProgress)
        {
            startTime = Mathf.Clamp01(startTime);
            endTime = Mathf.Clamp(endTime, startTime, 1f);
            float span = Mathf.Max(0.0001f, endTime - startTime);
            localProgress = Mathf.Clamp01((cycleProgress - startTime) / span);
            return cycleProgress >= startTime - 0.0001f && cycleProgress <= endTime + 0.0001f;
        }

        /// <summary>
        /// TimelineAsset内から指定したControllerRumbleClipを保持するTimelineClipを検索します。
        /// </summary>
        /// <param name="targetClip">検索対象のクリップアセット。</param>
        /// <param name="timelineAsset">検索対象のTimelineAsset。</param>
        /// <param name="foundClip">見つかったTimelineClip。</param>
        /// <returns>
        /// true：対応するTimelineClipが見つかりました。
        /// false：対応するTimelineClipが見つかりませんでした。
        /// </returns>
        private static bool TryFindTimelineClip(
            ControllerRumbleClip targetClip,
            TimelineAsset timelineAsset,
            out TimelineClip foundClip)
        {
            foundClip = null;
            TimelineClip[] selectedClips = TimelineEditor.selectedClips;
            if (selectedClips != null)
            {
                for (int i = 0; i < selectedClips.Length; ++i)
                {
                    if (selectedClips[i] != null && ReferenceEquals(selectedClips[i].asset, targetClip))
                    {
                        foundClip = selectedClips[i];
                        return true;
                    }
                }
            }

            if (timelineAsset == null)
            {
                return false;
            }

            foreach (TrackAsset track in timelineAsset.GetOutputTracks())
            {
                foreach (TimelineClip clip in track.GetClips())
                {
                    if (ReferenceEquals(clip.asset, targetClip))
                    {
                        foundClip = clip;
                        return true;
                    }
                }
            }
            return false;
        }
    }
}