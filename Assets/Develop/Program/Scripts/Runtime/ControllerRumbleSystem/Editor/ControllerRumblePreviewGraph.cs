using UnityEditor;
using UnityEngine;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>
    /// モーターの最終出力波形と、InspectorテストおよびTimeline同期再生バーを描画します。
    /// </summary>
    internal static class ControllerRumblePreviewGraph
    {
        // グラフの解像度と描画サイズ定数です。
        private const int SAMPLE_COUNT = 193;
        private const float GRAPH_HEIGHT = 92f;
        private const float AXIS_WIDTH = 30f;
        private const float AXIS_HEIGHT = 17f;
        private const float PADDING = 6f;
        private const float LINE_WIDTH = 2f;
        private const float MARKER_SIZE = 6f;
        private const float MIN_DURATION = 0.001f;

        // ポリライン描画用の頂点配列キャッシュです。
        private static readonly Vector3[] m_points = new Vector3[SAMPLE_COUNT];
        // グラフ描画用の配色定義です。
        private static readonly Color m_background = new Color(0.13f, 0.13f, 0.13f);
        private static readonly Color m_gridColor = new Color(0.32f, 0.32f, 0.32f);
        private static readonly Color m_testCursorColor = new Color(1f, 0.93f, 0.35f);
        private static readonly Color m_timelineCursorColor = new Color(0.25f, 0.95f, 1.0f);
        private static readonly Color m_axisColor = new Color(0.85f, 0.85f, 0.85f);

        /// <summary>
        /// 現在のテスト進行状況と左右の出力グラフを表示します（単体周期用）。
        /// </summary>
        internal static void Draw(
            UnityEditor.Editor owner,
            ControllerRumblePattern pattern,
            float duration,
            float strength,
            Color lowColor,
            Color highColor)
        {
            Draw(owner, pattern, duration, strength, lowColor, highColor, ControllerRumbleTimelineSync.CreateStandaloneContext(duration));
        }

        /// <summary>
        /// Timeline同期コンテキストを含めて左右の最終出力波形グラフを表示します。
        /// </summary>
        internal static void Draw(
            UnityEditor.Editor owner,
            ControllerRumblePattern pattern,
            float duration,
            float strength,
            Color lowColor,
            Color highColor,
            ControllerRumbleTimelineSync.SyncContext syncContext)
        {
            bool isTestPlaying = ControllerRumblePreview.IsPlayingFor(owner);
            float testProgress = isTestPlaying ? ControllerRumblePreview.TestProgress : 0f;
            double cycleDuration = isTestPlaying
                ? ControllerRumblePreview.TestDuration
                : Mathf.Max(MIN_DURATION, syncContext.HasTimelineClip ? syncContext.CycleDuration : duration);
            strength = Mathf.Clamp01(strength);

            float totalFrames = (float)cycleDuration * syncContext.FrameRate;
            float activeProgress = isTestPlaying ? testProgress : syncContext.CycleProgress;
            Vector2 evaluatedAtCursor = pattern.Evaluate(activeProgress) * strength;
            Vector2 activeMotors = isTestPlaying ? ControllerRumblePreview.Motors : evaluatedAtCursor;

            EditorGUILayout.Space(4f);
            EditorGUILayout.LabelField("最終出力波形グラフ / 再生位置（60fpsフレーム対応）", EditorStyles.boldLabel);

            string statusText = isTestPlaying
                ? $"テスト再生中（{ControllerRumblePreview.TestCycleNumber}周期目）"
                : syncContext.HasTimelineClip
                ? (syncContext.IsPlayheadInsideClip ? $"Timeline同期中（現在 {syncContext.CurrentCycleFrame:0.0}F / {totalFrames:0.0}F）" : "Timeline同期中（再生ヘッドはクリップ外）")
                : "停止 / 待機";
            EditorGUILayout.LabelField("状態", statusText);

            Rect progressRect = EditorGUILayout.GetControlRect();
            string progressLabel = isTestPlaying
                ? $"テスト: {ControllerRumblePreview.TestCycleTime:F3} / {cycleDuration:F3} 秒 ({testProgress * totalFrames:0.0}F / {totalFrames:0.0}F)"
                : syncContext.HasTimelineClip
                ? $"Timeline再生バー: {syncContext.CurrentCycleFrame:0.0}F / {totalFrames:0.0}F ({activeProgress * cycleDuration:F3} / {cycleDuration:F3} 秒)"
                : $"周期 {cycleDuration:F3} 秒 ({totalFrames:0.0}F @ {syncContext.FrameRate:0}fps)";
            EditorGUI.ProgressBar(progressRect, activeProgress, progressLabel);

            if (isTestPlaying)
            {
                EditorGUILayout.LabelField("総テスト時間", $"{ControllerRumblePreview.TestElapsedTime:F2} / {ControllerRumblePreview.MAX_TEST_SECONDS:0} 秒（安全上限）");
            }

            DrawMotorGraph("低周波（左）最終出力", pattern, strength, true, lowColor, isTestPlaying, testProgress, activeMotors.x, syncContext, totalFrames);
            DrawMotorGraph("高周波（右）最終出力", pattern, strength, false, highColor, isTestPlaying, testProgress, activeMotors.y, syncContext, totalFrames);
            EditorGUILayout.LabelField("横軸: フレーム位置 (0F ～ 周期末F) / 縦軸: モーター最終出力 (0～1) ※グラフ上ドラッグでTimelineシーク可能", EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>
        /// 単一モーターの最終合成出力波形と再生バー（Timelineおよびテスト再生）を描画します。
        /// </summary>
        private static void DrawMotorGraph(
            string label,
            ControllerRumblePattern pattern,
            float strength,
            bool isLow,
            Color color,
            bool isTestPlaying,
            float testProgress,
            float currentOutput,
            ControllerRumbleTimelineSync.SyncContext syncContext,
            float totalFrames)
        {
            bool showOutputValue = isTestPlaying || (syncContext.HasTimelineClip && syncContext.IsPlayheadInsideClip);
            EditorGUILayout.LabelField(label, showOutputValue ? $"現在位置の出力: {currentOutput:F3}" : "現在位置の出力: —");

            Rect area = EditorGUILayout.GetControlRect(false, GRAPH_HEIGHT);
            Rect plot = new Rect(
                area.x + AXIS_WIDTH,
                area.y + PADDING,
                Mathf.Max(10f, area.width - AXIS_WIDTH - PADDING),
                Mathf.Max(10f, area.height - AXIS_HEIGHT - PADDING));

            // グラフ上をクリック・ドラッグした際にTimelineの再生バーをそのフレームへシークします。
            Event ev = Event.current;
            if (syncContext.HasTimelineClip && (ev.type == EventType.MouseDown || ev.type == EventType.MouseDrag) && ev.button == 0 && plot.Contains(ev.mousePosition))
            {
                float seekNorm = Mathf.Clamp01(Mathf.InverseLerp(plot.xMin, plot.xMax, ev.mousePosition.x));
                ControllerRumbleTimelineSync.SeekTimelineToProgress(syncContext, seekNorm, true);
                ev.Use();
            }

            if (ev.type != EventType.Repaint || area.width <= AXIS_WIDTH + (PADDING * 2f))
            {
                return;
            }

            EditorGUI.DrawRect(area, m_background);
            for (int i = 0; i <= 4; ++i)
            {
                float ratio = i / 4f;
                float x = Mathf.Lerp(plot.xMin, plot.xMax, ratio);
                float y = Mathf.Lerp(plot.yMin, plot.yMax, ratio);
                EditorGUI.DrawRect(new Rect(x, plot.yMin, 1f, plot.height), m_gridColor);
                EditorGUI.DrawRect(new Rect(plot.xMin, y, plot.width, 1f), m_gridColor);
            }

            // 最終出力（エンベロープ・パルス・初撃アタック・バランス合成後）をサンプリングして描画します。
            for (int i = 0; i < SAMPLE_COUNT; ++i)
            {
                float sampleProgress = i / (float)(SAMPLE_COUNT - 1);
                Vector2 output = pattern.Evaluate(sampleProgress) * strength;
                float value = isLow ? output.x : output.y;
                m_points[i] = new Vector3(
                    Mathf.Lerp(plot.xMin, plot.xMax, sampleProgress),
                    Mathf.Lerp(plot.yMax, plot.yMin, Mathf.Clamp01(value)),
                    0f);
            }

            Handles.BeginGUI();
            Color previousColor = Handles.color;
            Handles.color = color;
            Handles.DrawAAPolyLine(LINE_WIDTH, m_points);
            Handles.color = previousColor;
            Handles.EndGUI();

            // Timeline同期再生バー（シアン色）を描画します。
            if (syncContext.HasTimelineClip)
            {
                float tlProgress = Mathf.Clamp01(syncContext.CycleProgress);
                Vector2 tlOutputVec = pattern.Evaluate(tlProgress) * strength;
                float tlValue = isLow ? tlOutputVec.x : tlOutputVec.y;
                float tlX = Mathf.Lerp(plot.xMin, plot.xMax, tlProgress);
                float tlY = Mathf.Lerp(plot.yMax, plot.yMin, Mathf.Clamp01(tlValue));
                Color tlColor = syncContext.IsPlayheadInsideClip
                    ? m_timelineCursorColor
                    : new Color(m_timelineCursorColor.r, m_timelineCursorColor.g, m_timelineCursorColor.b, 0.35f);

                EditorGUI.DrawRect(new Rect(tlX - (LINE_WIDTH * 0.5f), plot.yMin, LINE_WIDTH, plot.height), tlColor);
                EditorGUI.DrawRect(new Rect(tlX - (MARKER_SIZE * 0.5f), tlY - (MARKER_SIZE * 0.5f), MARKER_SIZE, MARKER_SIZE), tlColor);
            }

            // Inspectorテスト再生中カーソル（黄色）を描画します。
            if (isTestPlaying)
            {
                float cursorX = Mathf.Lerp(plot.xMin, plot.xMax, Mathf.Clamp01(testProgress));
                float cursorY = Mathf.Lerp(plot.yMax, plot.yMin, Mathf.Clamp01(currentOutput));
                EditorGUI.DrawRect(new Rect(cursorX - (LINE_WIDTH * 0.5f), plot.yMin, LINE_WIDTH, plot.height), m_testCursorColor);
                EditorGUI.DrawRect(new Rect(cursorX - (MARKER_SIZE * 0.5f), cursorY - (MARKER_SIZE * 0.5f), MARKER_SIZE, MARKER_SIZE), m_testCursorColor);
            }

            // 縦軸（強度）と横軸（フレーム数＆パーセント）のラベルを描画します。
            Color previousContentColor = GUI.contentColor;
            GUI.contentColor = m_axisColor;
            GUI.Label(new Rect(area.x + 3f, plot.yMin - 5f, AXIS_WIDTH, AXIS_HEIGHT), "1.0", EditorStyles.miniLabel);
            GUI.Label(new Rect(area.x + 3f, plot.yMax - 8f, AXIS_WIDTH, AXIS_HEIGHT), "0.0", EditorStyles.miniLabel);
            GUI.Label(new Rect(plot.xMin, plot.yMax + 1f, 44f, AXIS_HEIGHT), "0F (0%)", EditorStyles.miniLabel);
            GUI.Label(new Rect(plot.center.x - 24f, plot.yMax + 1f, 56f, AXIS_HEIGHT), $"{totalFrames * 0.5f:0.0}F (50%)", EditorStyles.miniLabel);
            GUI.Label(new Rect(plot.xMax - 54f, plot.yMax + 1f, 58f, AXIS_HEIGHT), $"{totalFrames:0.0}F (100%)", EditorStyles.miniLabel);
            GUI.contentColor = previousContentColor;
        }
    }
}