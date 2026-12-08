using UnityEditor;
using UnityEngine;

/// <summary>電気属性被弾の調整項目を日本語で表示します。</summary>
[CustomEditor(typeof(PlayerElectricDamageParameterAsset))]
public sealed class PlayerElectricDamageParameterAssetEditor : Editor
{
    /// <summary>攻撃IDと状態別のデバフ設定を描画します。</summary>
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("m_electricAttackIdentifier"),
            new GUIContent("電気属性の攻撃ID", "Boss2の電気攻撃に同じAttackIdentifierを設定します。"));
        DrawSettings("地上で被弾した場合", "m_groundSettings");
        DrawSettings("レール上で被弾した場合", "m_railSettings");
        EditorGUILayout.Space();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("m_debugKey"),
            new GUIContent("デバッグ被弾キー"));
        serializedObject.ApplyModifiedProperties();
    }

    /// <summary>状態別の継続時間と速度低下量を表示します。</summary>
    private void DrawSettings(string title, string propertyName)
    {
        SerializedProperty settings = serializedObject.FindProperty(propertyName);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(settings.FindPropertyRelative("m_jumpLockDuration"),
            new GUIContent("ジャンプ制限時間（秒）"));
        EditorGUILayout.PropertyField(settings.FindPropertyRelative("m_chargeLockDuration"),
            new GUIContent("チャージ制限時間（秒）"));
        EditorGUILayout.PropertyField(settings.FindPropertyRelative("m_speedSlowDuration"),
            new GUIContent("最大速度低下時間（秒）"));
        EditorGUILayout.PropertyField(settings.FindPropertyRelative("m_maxSpeedReduction"),
            new GUIContent("最大速度の低下量"));
    }
}
