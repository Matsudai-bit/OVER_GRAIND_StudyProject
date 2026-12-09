using UnityEditor;
using UnityEngine;

/// <summary>電気属性被弾コンポーネントのデバッグ項目を日本語で表示します。</summary>
[CustomEditor(typeof(PlayerElectricDamageController))]
public sealed class PlayerElectricDamageControllerEditor : Editor
{
    /// <summary>設定アセットとデバッグモードを描画します。</summary>
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("m_parameterAsset"),
            new GUIContent("電気被弾設定アセット"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("m_debugMode"),
            new GUIContent("デバッグモード"));
        if (serializedObject.FindProperty("m_debugMode").boolValue)
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_applyDebugDamage"),
                new GUIContent("HPを減らす"));
            if (serializedObject.FindProperty("m_applyDebugDamage").boolValue)
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_debugDamage"),
                    new GUIContent("デバッグダメージ量"));
            EditorGUILayout.HelpBox("Play中、F9でその場マヒ、Nで吹き飛び後マヒを再現します。キーは設定アセットで変更できます。", MessageType.Info);
        }
        serializedObject.ApplyModifiedProperties();
    }
}
