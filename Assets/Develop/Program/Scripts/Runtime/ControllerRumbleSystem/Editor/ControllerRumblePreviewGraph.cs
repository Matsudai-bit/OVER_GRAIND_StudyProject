using UnityEditor;
using UnityEngine;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>Inspectorテストのモーター出力と現在のカーブ評価位置を描画します。</summary>
    internal static class ControllerRumblePreviewGraph
    {
        // グラフの解像度と描画サイズ。
        private const int SAMPLE_COUNT = 129;
        private const float GRAPH_HEIGHT = 88f;
        private const float AXIS_WIDTH = 28f;
        private const float AXIS_HEIGHT = 17f;
        private const float PADDING = 6f;
        private const float LINE_WIDTH = 2f;
        private const float MARKER_SIZE = 6f;
        private const float MIN_DURATION = 0.001f;

        // 毎回配列を生成しないよう、左右の描画で共用します。
        private static readonly Vector3[] m_points = new Vector3[SAMPLE_COUNT];
        private static readonly Color m_background = new Color(0.13f, 0.13f, 0.13f);
        private static readonly Color m_gridColor = new Color(0.35f, 0.35f, 0.35f);
        private static readonly Color m_cursorColor = new Color(1f, 0.93f, 0.35f);
        private static readonly Color m_axisColor = new Color(0.85f, 0.85f, 0.85f);

        /// <summary>現在のテスト進行状況と左右の出力グラフを表示します。</summary>
        internal static void Draw(UnityEditor.Editor owner, ControllerRumblePattern pattern,
            float duration, float strength, Color lowColor, Color highColor)
        {
            bool isPlaying = ControllerRumblePreview.IsPlayingFor(owner);
            float progress = isPlaying ? ControllerRumblePreview.TestProgress : 0f;
            double cycleDuration = isPlaying ? ControllerRumblePreview.TestDuration : Mathf.Max(MIN_DURATION, duration);
            Vector2 motors = isPlaying ? ControllerRumblePreview.Motors : Vector2.zero;
            strength = Mathf.Clamp01(strength);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("振動カーブ / 再生位置", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("状態", isPlaying ? $"再生中（{ControllerRumblePreview.TestCycleNumber}周期目）" : "停止 / 待機");
            Rect progressRect = EditorGUILayout.GetControlRect();
            string progressLabel = isPlaying
                ? $"{ControllerRumblePreview.TestCycleTime:F3} / {cycleDuration:F3} 秒  ({progress:P0})"
                : $"停止 / 周期 {cycleDuration:F3} 秒";
            EditorGUI.ProgressBar(progressRect, progress, progressLabel);
            if (isPlaying)
                EditorGUILayout.LabelField("総再生時間", $"{ControllerRumblePreview.TestElapsedTime:F2} / {ControllerRumblePreview.MAX_TEST_SECONDS:0} 秒（安全上限）");
            else
                EditorGUILayout.LabelField("総再生時間", "—");

            // レイアウトと再描画で同じコントロール領域を確保します。
            DrawMotorGraph("低周波（左）", pattern, strength, true, lowColor, isPlaying, progress, motors.x);
            DrawMotorGraph("高周波（右）", pattern, strength, false, highColor, isPlaying, progress, motors.y);
            EditorGUILayout.LabelField("横軸: 周期内の再生位置 / 縦軸: モーター出力 (0～1)", EditorStyles.wordWrappedMiniLabel);
        }

        /// <summary>共通の振動評価をサンプリングし、現在位置を重ねて描画します。</summary>
        private static void DrawMotorGraph(string label, ControllerRumblePattern pattern, float strength,
            bool isLow, Color color, bool isPlaying, float progress, float currentOutput)
        {
            EditorGUILayout.LabelField(label, isPlaying ? $"出力 {currentOutput:F3}" : "出力 —");
            Rect area = EditorGUILayout.GetControlRect(false, GRAPH_HEIGHT);
            if (Event.current.type != EventType.Repaint || area.width <= AXIS_WIDTH + PADDING * 2f) return;

            // グラフの描画領域を軸ラベル分だけ内側に確保します。
            Rect plot = new Rect(area.x + AXIS_WIDTH, area.y + PADDING,
                area.width - AXIS_WIDTH - PADDING, area.height - AXIS_HEIGHT - PADDING);
            EditorGUI.DrawRect(area, m_background);
            for (int i = 0; i <= 4; i++)
            {
                float ratio = i / 4f;
                float x = Mathf.Lerp(plot.xMin, plot.xMax, ratio);
                float y = Mathf.Lerp(plot.yMin, plot.yMax, ratio);
                EditorGUI.DrawRect(new Rect(x, plot.yMin, 1f, plot.height), m_gridColor);
                EditorGUI.DrawRect(new Rect(plot.xMin, y, plot.width, 1f), m_gridColor);
            }

            // 実際の出力と同じEvaluateを使用するため、基本強度・倍率も反映されます。
            for (int i = 0; i < SAMPLE_COUNT; i++)
            {
                float sampleProgress = i / (float)(SAMPLE_COUNT - 1);
                Vector2 output = pattern.Evaluate(sampleProgress) * strength;
                float value = isLow ? output.x : output.y;
                m_points[i] = new Vector3(Mathf.Lerp(plot.xMin, plot.xMax, sampleProgress),
                    Mathf.Lerp(plot.yMax, plot.yMin, Mathf.Clamp01(value)), 0f);
            }
            Handles.BeginGUI();
            Color previousColor = Handles.color;
            Handles.color = color;
            Handles.DrawAAPolyLine(LINE_WIDTH, m_points);
            Handles.color = previousColor;
            Handles.EndGUI();

            // 再生中は黄色のカーソルと出力点を左右それぞれのグラフに表示します。
            if (isPlaying)
            {
                float cursorX = Mathf.Lerp(plot.xMin, plot.xMax, Mathf.Clamp01(progress));
                float cursorY = Mathf.Lerp(plot.yMax, plot.yMin, Mathf.Clamp01(currentOutput));
                EditorGUI.DrawRect(new Rect(cursorX - LINE_WIDTH * 0.5f, plot.yMin, LINE_WIDTH, plot.height), m_cursorColor);
                EditorGUI.DrawRect(new Rect(cursorX - MARKER_SIZE * 0.5f, cursorY - MARKER_SIZE * 0.5f,
                    MARKER_SIZE, MARKER_SIZE), m_cursorColor);
            }

            Color previousContentColor = GUI.contentColor;
            GUI.contentColor = m_axisColor;
            GUI.Label(new Rect(area.x + 3f, plot.yMin - 5f, AXIS_WIDTH, AXIS_HEIGHT), "1.0", EditorStyles.miniLabel);
            GUI.Label(new Rect(area.x + 3f, plot.yMax - 8f, AXIS_WIDTH, AXIS_HEIGHT), "0.0", EditorStyles.miniLabel);
            GUI.Label(new Rect(plot.xMin, plot.yMax + 1f, AXIS_WIDTH, AXIS_HEIGHT), "0%", EditorStyles.miniLabel);
            GUI.Label(new Rect(plot.center.x - 12f, plot.yMax + 1f, AXIS_WIDTH, AXIS_HEIGHT), "50%", EditorStyles.miniLabel);
            GUI.Label(new Rect(plot.xMax - 30f, plot.yMax + 1f, 32f, AXIS_HEIGHT), "100%", EditorStyles.miniLabel);
            GUI.contentColor = previousContentColor;
        }
    }
}
