using UnityEditor;
using UnityEngine;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>プリセットとTimelineで共通のInspector UIを提供します。</summary>
    internal static class ControllerRumbleInspectorGUI
    {
        private static readonly Color m_lowColor = new Color(0.26f, 0.65f, 1f);
        private static readonly Color m_highColor = new Color(1f, 0.55f, 0.25f);
        private static readonly Color m_distanceColor = new Color(0.35f, 0.8f, 0.45f);
        private static readonly Rect m_curveRange = new Rect(0f, 0f, 1f, 1f);

        internal static void DrawPattern(SerializedProperty pattern)
        {
            if (pattern == null) return;
            DrawMotor(pattern, "低周波モーター（通常は左）", "m_lowStrength", "m_lowCurve", m_lowColor);
            DrawMotor(pattern, "高周波モーター（通常は右）", "m_highStrength", "m_highCurve", m_highColor);

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("競合制御", EditorStyles.boldLabel);
            SerializedProperty priority = pattern.FindPropertyRelative("m_priority");
            priority.intValue = EditorGUILayout.IntField(new GUIContent("優先度", "大きいほど優先。PRIORITYモードで使用します。"), priority.intValue);

            EditorGUILayout.Space();
            DrawHeading("距離減衰（3D再生のみ）", m_distanceColor);
            SerializedProperty min = pattern.FindPropertyRelative("m_minDistance");
            SerializedProperty max = pattern.FindPropertyRelative("m_maxDistance");
            min.floatValue = Mathf.Max(0f, EditorGUILayout.FloatField("最小距離", min.floatValue));
            max.floatValue = Mathf.Max(min.floatValue, EditorGUILayout.FloatField("最大距離", max.floatValue));
            DrawCurve(pattern.FindPropertyRelative("m_distanceCurve"), "距離減衰カーブ", m_distanceColor);
            EditorGUILayout.HelpBox("最小距離までは100%、最大距離を超えると0%。カーブの横軸は距離の正規化値です。最小＝最大では境界を境に切り替えます。", MessageType.Info);
        }

        private static void DrawMotor(SerializedProperty pattern, string title, string strengthName,
            string curveName, Color color)
        {
            EditorGUILayout.Space();
            DrawHeading(title, color);
            SerializedProperty strength = pattern.FindPropertyRelative(strengthName);
            strength.floatValue = EditorGUILayout.Slider("基本強度", strength.floatValue, 0f, 1f);
            DrawCurve(pattern.FindPropertyRelative(curveName), "時間変化カーブ", color);
            EditorGUILayout.LabelField("横軸: 再生位置 0～1 / 縦軸: 強度倍率 0～1", EditorStyles.miniLabel);
        }

        private static void DrawHeading(string title, Color color)
        {
            Color oldColor = GUI.contentColor;
            GUI.contentColor = color;
            EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
            GUI.contentColor = oldColor;
        }

        private static void DrawCurve(SerializedProperty property, string label, Color color)
        {
            EditorGUI.BeginChangeCheck();
            AnimationCurve curve = EditorGUILayout.CurveField(new GUIContent(label), property.animationCurveValue, color, m_curveRange);
            if (EditorGUI.EndChangeCheck()) property.animationCurveValue = curve;
        }

        internal static void DrawPreview(UnityEditor.Editor owner, ControllerRumblePattern pattern, float duration, float strength, bool loop)
        {
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("テスト振動（Edit Mode）", EditorStyles.boldLabel);
            bool hasDevice = ControllerRumblePreviewSettings.GetGamepad() != null;
            EditorGUILayout.HelpBox("設定された周期のまま再生します。距離減衰・マスター設定は無視します。安全のため最大" +
                $"{ControllerRumblePreview.MAX_TEST_SECONDS:0}秒で停止します。Timeline Preview再生中・Play Modeではテスト不可。", MessageType.Info);
            EditorGUILayout.LabelField("再生方式", loop ? "ループ" : "単発");
            if (!hasDevice) EditorGUILayout.HelpBox("対応ゲームパッドを接続し、一度操作してください。", MessageType.Warning);
            using (new EditorGUI.DisabledScope(!hasDevice || !ControllerRumblePreview.CanOutput || ControllerRumbleTimelinePreview.IsPlaying() || pattern == null))
            {
                if (GUILayout.Button("テスト振動を再生")) ControllerRumblePreview.Play(owner, pattern, duration, strength, loop);
            }
            using (new EditorGUI.DisabledScope(!ControllerRumblePreview.IsPlayingFor(owner)))
            {
                if (GUILayout.Button("テスト振動を停止")) ControllerRumblePreview.Stop(owner);
            }

            // 編集カーブとは別に、実際の出力と再生位置を確認するグラフを表示します。
            if (pattern != null)
                ControllerRumblePreviewGraph.Draw(owner, pattern, duration, strength, m_lowColor, m_highColor);
        }
    }
}
