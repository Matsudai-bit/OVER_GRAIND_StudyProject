using UnityEditor;
using UnityEngine;

namespace ControllerRumbleSystem.Editor
{
    /// <summary>Timeline振動クリップの個別設定とテストを提供します。</summary>
    [CustomEditor(typeof(ControllerRumbleClip))]
    public sealed class ControllerRumbleClipInspector : UnityEditor.Editor
    {
        /// <summary>クリップInspectorを描画します。</summary>
        public override void OnInspectorGUI()
        {
            serializedObject.Update();
            SerializedProperty preset = serializedObject.FindProperty("m_preset");
            EditorGUILayout.PropertyField(preset, new GUIContent("振動プリセット"));
            if (preset.objectReferenceValue == null)
            {
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_duration"), new GUIContent("既定クリップ長（秒）"));
                ControllerRumbleInspectorGUI.DrawPattern(serializedObject.FindProperty("m_pattern"));
            }
            else EditorGUILayout.HelpBox("プリセットの左右カーブ・優先度・距離設定を使用します。", MessageType.Info);

            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_strengthMultiplier"));
            SerializedProperty spatial = serializedObject.FindProperty("m_useDistanceAttenuation");
            EditorGUILayout.PropertyField(spatial, new GUIContent("距離減衰を使用"));
            if (spatial.boolValue) EditorGUILayout.PropertyField(serializedObject.FindProperty("m_followTarget"), new GUIContent("振動発生源"));
            EditorGUILayout.HelpBox("TimelineのDurationが実際の再生長です。プリセットのループ設定は使用しません。Ease In/OutはTimeline標準設定を使用します。下のテストは既定クリップ長の単発再生です。TimelineのEase In/Outやブレンドは適用されません。", MessageType.Info);
            // 再生中の設定変更で、古いテスト出力が残らないようにします。
            if (serializedObject.ApplyModifiedProperties()) ControllerRumblePreview.Stop(this);

            ControllerRumbleClip clip = (ControllerRumbleClip)target;
            ControllerRumbleInspectorGUI.DrawPreview(this, clip.Pattern, (float)clip.duration, clip.StrengthMultiplier, false);
        }

        private void OnDisable() => ControllerRumblePreview.Stop(this);
    }
}
