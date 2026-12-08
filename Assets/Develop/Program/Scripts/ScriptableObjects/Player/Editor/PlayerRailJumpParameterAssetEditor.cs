using UnityEditor;
using UnityEngine;

/// <summary>レールジャンプと飛び移りの調整値を日本語で表示します。</summary>
[CustomEditor(typeof(PlayerRailJumpParameterAsset))]
public sealed class PlayerRailJumpParameterAssetEditor : Editor
{
    /// <summary>各設定値を用途と単位を添えて表示します。</summary>
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.LabelField("通常のレールジャンプ", EditorStyles.boldLabel);
        EditorGUILayout.PropertyField(serializedObject.FindProperty("m_parameters"), new GUIContent("ジャンプ設定"), true);
        EditorGUILayout.Space();
        EditorGUILayout.LabelField("隣接レールへの飛び移り", EditorStyles.boldLabel);
        SerializedProperty transfer = serializedObject.FindProperty("m_transferParameters");
        Draw(transfer, "m_horizontalInputThreshold", "左右入力の閾値", "スティックX軸の絶対値。角度は考慮しません。");
        Draw(transfer, "m_searchDistance", "レール判定距離 (m)", "搭乗中レールから候補レールまでの最大水平距離。");
        Draw(transfer, "m_maxHeightDifference", "最大高低差 (m)", "候補レールとの許容高低差。");
        Draw(transfer, "m_minParallelDot", "平行度の閾値", "1に近いほど平行なレールのみ対象にします。");
        Draw(transfer, "m_sampleCount", "レール形状の判定精度", "大きいほど最近点の判定精度が上がります。");
        Draw(transfer, "m_transferDuration", "飛び移り時間 (秒)", "入力から着地までの時間。");
        Draw(transfer, "m_cooldown", "飛び移りクールダウン (秒)", "飛び移り開始から、次に飛び移れるまでの時間。");
        Draw(transfer, "m_jumpHeight", "飛び移りの高さ (m)", "飛び移り中の弧の最高高度。");
        Draw(transfer, "m_obstacleLayers", "飛び移りを妨げるLayer", "初期値はBossとGroundです。PlayerのCapsuleで移動経路を事前判定します。");
        serializedObject.ApplyModifiedProperties();
    }

    /// <summary>設定項目を日本語のラベルと説明で描画します。</summary>
    private static void Draw(SerializedProperty parent, string name, string label, string tooltip)
    {
        EditorGUILayout.PropertyField(parent.FindPropertyRelative(name), new GUIContent(label, tooltip));
    }

}
