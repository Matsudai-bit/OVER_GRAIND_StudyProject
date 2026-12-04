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
            serializedObject.ApplyModifiedProperties();

            ControllerRumblePreset preset = (ControllerRumblePreset)target;
            ControllerRumbleInspectorGUI.DrawPreview(this, preset.Pattern, preset.Duration, 1f);
        }

        private void OnDisable() => ControllerRumblePreview.Stop(this);
    }
}
