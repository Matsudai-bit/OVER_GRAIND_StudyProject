using UnityEditor;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>振動プリセットの編集とテストを提供します。</summary>
    [CustomEditor(typeof(ControllerRumblePreset))]
    public sealed class ControllerRumblePresetEditor : UnityEditor.Editor
    {
        /// <summary>プリセットInspectorを描画します。</summary>
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_duration"));
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_loop"));
            ControllerRumbleInspectorGUI.DrawPattern(serializedObject.FindProperty("m_pattern"));
            // 再生中に設定が変わった場合は、古い周期のテストを停止します。
            if (serializedObject.ApplyModifiedProperties()) ControllerRumblePreview.Stop(this);

            ControllerRumblePreset preset = (ControllerRumblePreset)target;
            ControllerRumbleInspectorGUI.DrawPreview(this, preset.Pattern, preset.Duration, 1f, preset.Loop);
        }

        private void OnDisable() => ControllerRumblePreview.Stop(this);
    }
}
