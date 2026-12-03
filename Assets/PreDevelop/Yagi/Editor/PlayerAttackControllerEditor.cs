using UnityEditor;
using UnityEngine;

/// <summary>
/// 攻撃コントローラーの従来の多段ヒットレートを表示するInspectorです。
/// </summary>
[CustomEditor(typeof(PlayerAttackController))]
[CanEditMultipleObjects]
public sealed class PlayerAttackControllerEditor : Editor
{
    private SerializedProperty m_baseHitsPerSecond;
    private SerializedProperty m_chargedHitsPerSecond;

    /// <summary>
    /// 編集対象のシリアライズ済みプロパティを取得します。
    /// </summary>
    private void OnEnable()
    {
        m_baseHitsPerSecond = serializedObject.FindProperty("m_baseHitsPerSecond");
        m_chargedHitsPerSecond = serializedObject.FindProperty("m_chargedHitsPerSecond");
    }

    /// <summary>
    /// 既存の参照設定と、チャージ残量別の攻撃レートを表示します。
    /// </summary>
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));
        }

        DrawPropertiesExcluding(serializedObject,
            "m_Script", "m_baseHitsPerSecond", "m_chargedHitsPerSecond");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("従来の攻撃レート（Hit/秒）", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(m_baseHitsPerSecond,
            new GUIContent("空中攻撃の基準値", "空中連続攻撃で使用する基準レート。"));
        EditorGUILayout.PropertyField(m_chargedHitsPerSecond,
            new GUIContent("旧チャージ残存時", "互換用の値。地上連続攻撃はブーストランク設定を使用します。"));
        EditorGUILayout.HelpBox(
            "地上連続攻撃のランク別Hit/秒はPlayerBoostChargingParameterAssetで設定します。" +
            "実際のヒットレートには移動速度低下による減衰が適用されます。",
            MessageType.Info);

        serializedObject.ApplyModifiedProperties();
    }
}
