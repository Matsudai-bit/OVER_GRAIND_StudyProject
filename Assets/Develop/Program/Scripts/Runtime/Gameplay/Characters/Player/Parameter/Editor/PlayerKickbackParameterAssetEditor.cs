using UnityEditor;
using UnityEngine;

/// <summary>キックバック設定を用途別の日本語ラベルで表示します。</summary>
[CustomEditor(typeof(PlayerKickbackParameterAsset))]
public sealed class PlayerKickbackParameterAssetEditor : Editor
{
    /// <summary>発動、時間、爆発、着地、ランク別設定を描画します。</summary>
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        EditorGUILayout.HelpBox("変更内容は、このアセットを参照するプレイヤーに適用されます。時間は実時間の秒数です。", MessageType.Info);

        DrawSection("発動条件");
        Draw("m_requiredGaugeRate", "必要Vゲージ割合", "0～1。発動時にゲージをすべて消費します。");
        Draw("m_backwardInputThreshold", "後方入力の判定値", "Lスティックの下方向入力がこの値以上で発動します。");

        DrawSection("スローモーション・離脱");
        Draw("m_slowMotionScale", "ゲーム全体の時間倍率", "0.25なら通常の25%の速度になります。");
        Draw("m_noChargeTimeout", "未チャージ時の下降開始時間（秒）", "LTを押さない場合、この時間で上昇を止めます。スローモーションは接地まで続きます。");
        Draw("m_naturalLandingDelay", "自然着地判定の開始時間（秒）", "離脱直後に接地中と判定されることを防ぎます。");
        Draw("m_launchHeight", "離脱時の上昇速度", "離脱開始時に与える上方向の初速です。");
        Draw("m_airFacingTurnSpeed", "空中での向き変更速度（度/秒）", "Lスティック方向へPlayer本体が向く速度です。時間倍率の影響を受けません。");

        DrawSection("爆発");
        Draw("m_explosionForwardOffset", "爆発位置の前方距離（m）");
        Draw("m_explosionRadius", "爆発半径（m）");
        Draw("m_explosionDamage", "爆発ダメージ");
        Draw("m_explosionTargetLayers", "ダメージ対象レイヤー");
        Draw("m_explosionEffectPrefab", "爆発エフェクトPrefab");
        Draw("m_explosionEffectLifetime", "エフェクト破棄までの時間（秒）");

        DrawSection("着地判定");
        Draw("m_groundProbeStartHeight", "地面探索の開始高さ（m）");
        Draw("m_groundProbeDistance", "地面探索の距離（m）");
        Draw("m_landingClearance", "着地時の地面との余白（m）");

        DrawRank("m_rank1Settings", "ランク1");
        DrawRank("m_rank2Settings", "ランク2");
        DrawRank("m_rank3Settings", "ランク3");
        serializedObject.ApplyModifiedProperties();
    }

    /// <summary>設定グループの見出しを表示します。</summary>
    private static void DrawSection(string title)
    {
        EditorGUILayout.Space();
        EditorGUILayout.LabelField(title, EditorStyles.boldLabel);
    }

    /// <summary>日本語の名前と説明を指定してプロパティを描画します。</summary>
    private void Draw(string propertyName, string label, string tooltip = "")
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property != null)
            EditorGUILayout.PropertyField(property, new GUIContent(label, tooltip));
    }

    /// <summary>ランクごとの離脱距離、リチャージ速度、継続時間を描画します。</summary>
    private void DrawRank(string propertyName, string label)
    {
        DrawSection(label);
        SerializedProperty rank = serializedObject.FindProperty(propertyName);
        if (rank == null) return;
        EditorGUILayout.PropertyField(rank.FindPropertyRelative("m_retreatDistance"), new GUIContent("離脱距離（m）"));
        EditorGUILayout.PropertyField(rank.FindPropertyRelative("m_rechargeMultiplier"), new GUIContent("リチャージ速度倍率"));
        EditorGUILayout.PropertyField(rank.FindPropertyRelative("m_slowMotionDuration"),
            new GUIContent("離脱移動・チャージ継続時間（秒）", "離脱開始後はこの時間で水平移動を止めます。LTチャージ中はチャージ開始からこの時間で下降を始めます。着地までスローモーションを維持します。"));
    }
}
