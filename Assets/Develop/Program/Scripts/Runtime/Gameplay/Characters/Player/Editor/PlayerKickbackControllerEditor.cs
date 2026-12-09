using UnityEditor;
using UnityEngine;

/// <summary>キックバックコンポーネントの参照を日本語で表示します。</summary>
[CustomEditor(typeof(PlayerKickbackController))]
public sealed class PlayerKickbackControllerEditor : Editor
{
    /// <summary>設定アセット、時間管理、シーケンス通知を表示します。</summary>
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.PropertyField(serializedObject.FindProperty("m_parameterAsset"),
            new GUIContent("キックバック設定", "数値と爆発エフェクトは、このアセットで編集します。"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("m_timeScaleManager"),
            new GUIContent("時間管理（任意）", "未設定の場合は既存の管理コンポーネントを使用し、なければ生成します。"));
        EditorGUILayout.PropertyField(serializedObject.FindProperty("m_sequenceChangedEvent"),
            new GUIContent("カットシーン開始イベント", "シーケンス開始時にキックバックを終了して着地します。"));
        serializedObject.ApplyModifiedProperties();
    }
}
