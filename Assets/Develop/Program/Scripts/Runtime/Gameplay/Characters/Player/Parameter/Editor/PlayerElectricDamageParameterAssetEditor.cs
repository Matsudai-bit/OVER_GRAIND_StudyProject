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
        EditorGUILayout.LabelField("Boss2 電気攻撃の種類", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("m_electricAttackIdentifier"),
            new GUIContent("その場でマヒする攻撃ID"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("m_knockbackAttackIdentifier"),
            new GUIContent("吹き飛び後にマヒする攻撃ID"));
        SerializedProperty stationaryId = serializedObject.FindProperty("m_electricAttackIdentifier");
        SerializedProperty knockbackId = serializedObject.FindProperty("m_knockbackAttackIdentifier");
        if (stationaryId.objectReferenceValue != null &&
            stationaryId.objectReferenceValue == knockbackId.objectReferenceValue)
            EditorGUILayout.HelpBox("2種類の攻撃IDには別々のアセットを指定してください。", MessageType.Warning);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("m_knockbackProfile"),
            new GUIContent("吹き飛び設定", "未設定時はPlayerの標準ノックバック設定を使用します。"));
        DrawKnockbackProfile();
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("マヒの制限時間は、その場で被弾した直後、または吹き飛び被弾が終了した時点から開始します。", MessageType.Info);
        DrawSettings("地上で被弾した場合", "m_groundSettings");
        DrawSettings("レール上で被弾した場合", "m_railSettings");
        EditorGUILayout.Space();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("m_debugKey"),
            new GUIContent("その場でマヒ：デバッグキー"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("m_knockbackDebugKey"),
            new GUIContent("吹き飛び後にマヒ：デバッグキー"));
        if (serializedObject.FindProperty("m_debugKey").intValue ==
            serializedObject.FindProperty("m_knockbackDebugKey").intValue)
            EditorGUILayout.HelpBox("デバッグキーを別々に設定してください。", MessageType.Warning);
        serializedObject.ApplyModifiedProperties();
    }

    /// <summary>Boss2の吹き飛び設定を同じInspectorで日本語表示します。</summary>
    private void DrawKnockbackProfile()
    {
        PlayerKnockbackProfile profile = serializedObject.FindProperty("m_knockbackProfile")
            .objectReferenceValue as PlayerKnockbackProfile;
        if (profile == null) return;

        SerializedObject profileObject = new SerializedObject(profile);
        profileObject.Update();
        EditorGUI.indentLevel++;
        EditorGUILayout.PropertyField(profileObject.FindProperty("m_knockbackRate"),
            new GUIContent("ノックバック倍率"));
        EditorGUILayout.PropertyField(profileObject.FindProperty("m_horizontalSpeed"),
            new GUIContent("水平吹き飛び速度"));
        EditorGUILayout.PropertyField(profileObject.FindProperty("m_liftSpeed"),
            new GUIContent("上方向の吹き飛び速度"));
        EditorGUILayout.PropertyField(profileObject.FindProperty("m_duration"),
            new GUIContent("吹き飛び最大時間（秒）"));
        EditorGUILayout.PropertyField(profileObject.FindProperty("m_recoveryDuration"),
            new GUIContent("吹き飛び後の復帰待機（秒）"));
        EditorGUI.indentLevel--;
        profileObject.ApplyModifiedProperties();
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
