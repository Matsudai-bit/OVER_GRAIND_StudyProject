using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>Timelineの振動Preview設定と現在の出力を表示します。</summary>
    public sealed class ControllerRumblePreviewWindow : EditorWindow
    {
        private const double REPAINT_INTERVAL = 0.1;
        private const float MIN_WIDTH = 340f;
        private const float MIN_HEIGHT = 310f;
        private double m_nextRepaint;

        [MenuItem("Window/Controller Rumble/Timeline Preview")]
        private static void Open()
        {
            ControllerRumblePreviewWindow window = GetWindow<ControllerRumblePreviewWindow>("Rumble Preview");
            window.minSize = new Vector2(MIN_WIDTH, MIN_HEIGHT);
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Controller Rumble / Timeline Preview", EditorStyles.boldLabel);
            EditorGUILayout.HelpBox("Edit Mode専用です。TimelineのPreviewをONにし、再生ボタンで再生してください。設定はゲーム本編に影響しません。", MessageType.Info);

            using (new EditorGUI.DisabledScope(EditorApplication.isPlayingOrWillChangePlaymode))
            {
                ControllerRumblePreviewSettings.Enabled = EditorGUILayout.ToggleLeft(
                    "Timeline振動Previewを有効化", ControllerRumblePreviewSettings.Enabled);
                DrawDevice();
                ControllerRumblePreviewSettings.Strength = EditorGUILayout.Slider("Preview強度", ControllerRumblePreviewSettings.Strength, 0f, 1f);
                ControllerRumblePreviewSettings.BlendMode = (ControllerRumbleBlendMode)EditorGUILayout.EnumPopup("合成方式", ControllerRumblePreviewSettings.BlendMode);
                ControllerRumblePreviewSettings.Listener = (Transform)EditorGUILayout.ObjectField(
                    "距離減衰Listener", ControllerRumblePreviewSettings.Listener, typeof(Transform), true);
            }
            if (ControllerRumblePreviewSettings.GetGamepad() == null)
                EditorGUILayout.HelpBox("対応ゲームパッドが見つかりません。接続とInput Debuggerを確認してください。", MessageType.Warning);
            if (ControllerRumblePreviewSettings.Listener == null)
                EditorGUILayout.HelpBox("距離減衰を使用するクリップはListener未設定時に振動しません。2D振動には不要です。", MessageType.None);

            EditorGUILayout.Space();
            string status = EditorApplication.isPlayingOrWillChangePlaymode ? "Play Mode（Editor出力停止）" :
                ControllerRumblePreview.IsTimelinePlaying ? "Timeline再生中" :
                ControllerRumblePreview.IsActive ? "Inspectorテスト中" : "停止 / 待機";
            EditorGUILayout.LabelField("状態", status);
            EditorGUILayout.LabelField("出力デバイス", ControllerRumblePreview.Device?.displayName ?? "なし");
            DrawMotor("低周波（左）", ControllerRumblePreview.Motors.x);
            DrawMotor("高周波（右）", ControllerRumblePreview.Motors.y);
            if (GUILayout.Button("全振動を強制停止（Preview OFF）"))
            {
                ControllerRumblePreviewSettings.Enabled = false;
                ControllerRumblePreview.Stop();
            }
        }

        private static void DrawMotor(string label, float value)
        {
            Rect rect = EditorGUILayout.GetControlRect();
            EditorGUI.ProgressBar(rect, Mathf.Clamp01(value), $"{label} : {value:F2}");
        }

        private static void DrawDevice()
        {
            List<string> labels = new List<string> { "Auto (Gamepad.current)" };
            List<int> ids = new List<int> { 0 };
            foreach (Gamepad gamepad in Gamepad.all)
            {
                labels.Add($"{gamepad.displayName} (ID: {gamepad.deviceId})");
                ids.Add(gamepad.deviceId);
            }
            int selected = ids.IndexOf(ControllerRumblePreviewSettings.DeviceId);
            if (selected < 0)
            {
                selected = ids.Count;
                labels.Add($"切断中 (ID: {ControllerRumblePreviewSettings.DeviceId})");
                ids.Add(ControllerRumblePreviewSettings.DeviceId);
            }
            int next = EditorGUILayout.Popup("Gamepad", selected, labels.ToArray());
            if (next != selected)
            {
                ControllerRumblePreview.Stop();
                ControllerRumblePreviewSettings.DeviceId = ids[next];
            }
        }

        private void OnInspectorUpdate()
        {
            // ウィンドウ表示の更新頻度を制限します。振動処理とは独立しています。
            if (EditorApplication.timeSinceStartup < m_nextRepaint) return;
            m_nextRepaint = EditorApplication.timeSinceStartup + REPAINT_INTERVAL;
            Repaint();
        }
    }
}
