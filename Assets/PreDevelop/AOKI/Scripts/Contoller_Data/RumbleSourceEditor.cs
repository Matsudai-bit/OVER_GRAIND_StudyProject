#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(RumbleSource))]
[CanEditMultipleObjects]
public class RumbleSourceEditor : Editor
{
    private SerializedProperty m_rumbleAssetProp;
    private SerializedProperty m_playOnEnableProp;
    private SerializedProperty m_stopOnDisableProp;
    private SerializedProperty m_volumeProp;
    private SerializedProperty m_spatialPresetProp;
    private SerializedProperty m_overridePresetProp;
    private SerializedProperty m_spatialSettingsProp;

    private void OnEnable()
    {
        m_rumbleAssetProp = serializedObject.FindProperty("m_rumbleAsset");
        m_playOnEnableProp = serializedObject.FindProperty("m_playOnEnable");
        m_stopOnDisableProp = serializedObject.FindProperty("m_stopOnDisable");
        m_volumeProp = serializedObject.FindProperty("m_volume");
        m_spatialPresetProp = serializedObject.FindProperty("m_spatialPreset");
        m_overridePresetProp = serializedObject.FindProperty("m_overridePreset");
        m_spatialSettingsProp = serializedObject.FindProperty("m_spatialSettings");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        // 基本設定
        EditorGUILayout.PropertyField(m_rumbleAssetProp);
        EditorGUILayout.PropertyField(m_playOnEnableProp);
        EditorGUILayout.PropertyField(m_stopOnDisableProp);
        EditorGUILayout.PropertyField(m_volumeProp);

        EditorGUILayout.Space(8);
        EditorGUILayout.LabelField("3D Rumble Settings", EditorStyles.boldLabel);

        // プリセット設定
        EditorGUILayout.PropertyField(m_spatialPresetProp);

        bool hasPreset = m_spatialPresetProp.objectReferenceValue != null;
        if (hasPreset)
        {
            EditorGUILayout.PropertyField(m_overridePresetProp, new GUIContent("Override Preset"));
        }

        // プリセット未設定、または上書きONのときだけ詳細設定を表示
        if (!hasPreset || m_overridePresetProp.boolValue)
        {
            DrawSpatialSettings(m_spatialSettingsProp);
        }
        else
        {
            EditorGUILayout.HelpBox("プリセットの距離減衰設定が適用されています。", MessageType.Info);
        }

        serializedObject.ApplyModifiedProperties();

        // PlayMode中のテスト再生ボタン
        EditorGUILayout.Space(10);
        using (new EditorGUI.DisabledScope(!Application.isPlaying))
        {
            EditorGUILayout.BeginHorizontal();
            if (GUILayout.Button("Test Play"))
            {
                foreach (var t in targets)
                {
                    ((RumbleSource)t).Play();
                }
            }
            if (GUILayout.Button("Stop"))
            {
                foreach (var t in targets)
                {
                    ((RumbleSource)t).Stop();
                }
            }
            EditorGUILayout.EndHorizontal();
        }
        if (!Application.isPlaying)
        {
            EditorGUILayout.HelpBox("PlayMode中に「Test Play」で振動を確認できます。", MessageType.None);
        }
    }

    private void DrawSpatialSettings(SerializedProperty settingsProp)
    {
        var spatialBlend = settingsProp.FindPropertyRelative("m_spatialBlend");
        var rolloffMode = settingsProp.FindPropertyRelative("m_rolloffMode");
        var minDistance = settingsProp.FindPropertyRelative("m_minDistance");
        var maxDistance = settingsProp.FindPropertyRelative("m_maxDistance");
        var customCurve = settingsProp.FindPropertyRelative("m_customRolloffCurve");

        EditorGUI.indentLevel++;
        EditorGUILayout.PropertyField(spatialBlend);

        // 3D (SpatialBlend > 0) のときだけ距離設定を表示
        if (spatialBlend.floatValue > 0f)
        {
            EditorGUILayout.PropertyField(rolloffMode);
            EditorGUILayout.PropertyField(minDistance);
            EditorGUILayout.PropertyField(maxDistance);

            // RolloffMode == Custom のときだけカーブを表示
            if ((AudioRolloffMode)rolloffMode.enumValueIndex == AudioRolloffMode.Custom)
            {
                EditorGUILayout.PropertyField(customCurve);
            }
        }
        EditorGUI.indentLevel--;
    }
}
#endif