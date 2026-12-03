#if UNITY_EDITOR

using UnityEditor;
using UnityEngine;

/// <summary>
/// ブーストチャージ用パラメータを日本語で編集・確認するInspectorを表示します。
/// </summary>
[CustomEditor(typeof(PlayerBoostChargingParameterAsset))]
public sealed class PlayerBoostChargingParameterAssetEditor : Editor
{
    /// <summary>
    /// パラメータ編集用Inspectorを描画します。
    /// </summary>
    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.LabelField("チャージ基本設定", EditorStyles.boldLabel);
        DrawParameter("m_movingChargeAmountPerSecond", "移動中：1秒あたりの蓄積量", "1秒間に全ゲージへ蓄積するチャージ量。例：54なら必要量100のゲージは約1.85秒で満タンになります。");
        DrawParameter("m_stationaryChargeAmountPerSecond", "停止中：1秒あたりの蓄積量", "停止中に1秒間で蓄積するチャージ量。各ゲージの必要量で割ると充填率/秒になります。");
        DrawParameter("m_minBoostChargeRate", "ダッシュ最低割合", "全3本の必要量の合計に対する割合。この割合以上で解放するとダッシュします。");
        DrawParameter("m_chargeMoveSpeedRate", "チャージ中の開始時速度倍率", "チャージ開始時の実速度に掛ける倍率。チャージ終了までこの速度を維持します。");
        DrawParameter("m_minMovingChargeStartSpeed", "移動中チャージの最低開始速度", "現在の水平速度がこの値以上の場合のみ、移動中チャージを開始できます。停止中チャージには使用しません。");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("ブーストランク", EditorStyles.boldLabel);
        SerializedProperty ranks = serializedObject.FindProperty("m_rankSettings");
        for (int index = 0; index < 4; index++)
        {
            SerializedProperty rank = ranks.GetArrayElementAtIndex(index);
            EditorGUILayout.LabelField(index == 0 ? "ランク0（ブーストなし）" : $"ランク{index}", EditorStyles.boldLabel);
            if (index > 0)
                EditorGUILayout.PropertyField(rank.FindPropertyRelative("m_requiredCharge"),
                    new GUIContent("ゲージ必要量", "このランクのゲージ1本を満たすためのチャージ量。内部充填率は0～1です。"));
            EditorGUILayout.PropertyField(rank.FindPropertyRelative("m_initialBoostMaxSpeed"), new GUIContent("初速ダッシュ最高速度"));
            EditorGUILayout.PropertyField(rank.FindPropertyRelative("m_stableBoostMaxSpeed"), new GUIContent("通常ブースト最高速度"));
            EditorGUILayout.PropertyField(rank.FindPropertyRelative("m_hitsPerSecond"), new GUIContent("地上攻撃Hit/秒"));
            EditorGUILayout.PropertyField(rank.FindPropertyRelative("m_effectCount"), new GUIContent("エフェクト発生数（将来用）"));
            EditorGUILayout.PropertyField(rank.FindPropertyRelative("m_uiColor"), new GUIContent("UI色（将来用）"));
            EditorGUILayout.PropertyField(rank.FindPropertyRelative("m_uiSprite"), new GUIContent("UI画像（将来用）"));
            EditorGUILayout.PropertyField(rank.FindPropertyRelative("m_effectPrefab"), new GUIContent("エフェクト（将来用）"));
            EditorGUILayout.Space();
        }
        EditorGUILayout.HelpBox("ゲージはランク1→2→3の順に蓄積し、解放後は3→2→1の順に消費します。必要量100・90・80なら合計270です。", MessageType.Info);

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("入力判定", EditorStyles.boldLabel);
        DrawParameter("m_freeSteeringAngle", "方向固定前の自由旋回角度", "移動中チャージ開始時の進行方向から左右へこの角度以内なら自由に切り返せます。現在の進行方向が超えると、その側へ旋回方向を固定します（度）。");
        DrawParameter("m_steeringDeadZone", "スティックのデッドゾーン", "この値以下のスティック入力は無入力として扱います。");
        DrawParameter("m_forwardStickGraceAngle", "正面入力の角度猶予", "スティック前方を直進として扱う左右の角度（度）。境界を越えた旋回入力は滑らかに強くなります。");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("ドリフト旋回", EditorStyles.boldLabel);
        DrawParameter("m_driftOutwardDuration", "外側へ膨らむ時間", "通常入力時に、入力と逆側へ膨らむ時間（秒）。");
        DrawParameter("m_driftOutwardTurnRate", "外側へ膨らむ旋回倍率", "通常入力開始時の逆向き旋回の強さ。大きいほど外側へ膨らみます。");
        DrawParameter("m_driftTurnSpeedAtChargeStart", "チャージ開始時の旋回速度", "チャージ開始直後の最大旋回速度（度/秒）。");
        DrawParameter("m_driftTurnSpeedAtFullCharge", "フルチャージ時の旋回速度", "フルチャージ時の最大旋回速度（度/秒）。");
        DrawParameter("m_driftForwardTurnRate", "進行方向入力の旋回倍率", "最初に決めた進行方向へ入力したときの倍率。1で基準の旋回速度です。");
        DrawParameter("m_driftNeutralTurnRate", "無入力の旋回倍率", "無入力時に維持する内向き旋回の倍率。0で旋回しません。");
        DrawParameter("m_driftCounterTurnRate", "逆入力の旋回倍率", "逆入力でも旋回方向は維持されます。値を小さくするほど緩やかに曲がります。0で旋回しません。");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("ターゲット中の旋回設定", EditorStyles.boldLabel);
        DrawParameter("m_targetDriftForwardTurnRate", "前入力の旋回倍率", "ターゲットを中心に旋回中、スティックを前へ倒したときの倍率。入力は移動方向ではなく旋回の強さだけに反映されます。");
        DrawParameter("m_targetDriftNeutralTurnRate", "無入力の旋回倍率", "ターゲットを中心に旋回中、無入力時に使用する倍率。0でターゲット方向への旋回補正を行いません。");
        DrawParameter("m_targetDriftCounterTurnRate", "後ろ入力の旋回倍率", "ターゲットを中心に旋回中、スティックを後ろへ倒したときの倍率。入力は移動方向ではなく旋回の強さだけに反映されます。");
        DrawParameter("m_targetOrbitRadius", "維持する旋回距離", "対象との水平距離がこの値より大きい間は、前後入力に応じて内側へ入りながら旋回します。");
        DrawParameter("m_targetOrbitMaxInwardAngle", "接近時の最大内向き角度", "対象から遠い場合に接線方向を内側へ傾ける最大角度（度）。大きいほど素早く接近します。");
        DrawParameter("m_targetOrbitNeutralInwardRate", "無入力時の接近割合", "無入力時に適用する内向き角度の割合。前入力で1へ、後ろ入力で0へ変化します。");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("ドリフト共通設定", EditorStyles.boldLabel);
        DrawParameter("m_counterInputMovementAngle", "逆入力の外側移動角度", "逆入力中に移動方向を旋回外側へ傾ける角度。右旋回なら左側、左旋回なら右側へ移動します。");
        DrawParameter("m_driftSteeringResponseTime", "旋回入力の反応時間", "旋回入力へ到達するまでの時間（秒）。大きいほど入力変化が穏やかになります。");
        DrawParameter("m_facingRotationSpeed", "プレイヤーの向き変更速度", "プレイヤーの見た目が進行方向へ向く速度（度/秒）。");
        DrawParameter("m_stationaryChargeRotationSpeed", "停止中チャージの回転速度", "停止中に左右入力したときの回転速度（度/秒）。");
        DrawParameter("m_movingChargeSidewaysLookAngle", "移動中モデルの横滑り角度", "移動中チャージでモデルが進行方向に対して横を向く最大角度（度）。");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("カメラ", EditorStyles.boldLabel);
        DrawParameter("m_counterSteeringLookRate", "逆入力・無入力時の体の角度割合", "0で進行方向、1で通常入力と同じ横向き角度。旋回倍率とは独立して調整します。");
        DrawParameter("m_movingChargeCameraLookAngle", "移動中カメラの先読み角度", "チャージ中にカメラがカーブ内側を先読みする角度（度）。");
        DrawParameter("m_movingChargeCameraLookDuration", "移動中カメラの追従時間", "カメラが目標方向へ追従する時間（秒）。");
        DrawParameter("m_cameraDriftLookTurnSpeed", "停止中・解除時のカメラ旋回速度", "停止中チャージとチャージ解除時にカメラが向きを変える速度（度/秒）。");
        DrawParameter("m_cameraDriftLookBlendRate", "停止中カメラの追従割合", "停止中チャージでプレイヤーの向きをカメラへ反映する割合（0～1）。");

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("その他", EditorStyles.boldLabel);
        DrawParameter("m_noMoveInputGraceTime", "移動入力停止の猶予時間", "移動入力が一時的に途切れたとき、待機状態へ移るまでの猶予（秒）。");
        DrawParameter("m_speedLogInterval", "速度ログの出力間隔", "チャージ中の速度ログを出力する間隔（秒）。");

        serializedObject.ApplyModifiedProperties();

        PlayerBoostChargingParameterAsset parameterAsset =
            (PlayerBoostChargingParameterAsset)target;

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("計算値プレビュー", EditorStyles.boldLabel);
        using (new EditorGUI.DisabledScope(true))
        {
            EditorGUILayout.FloatField("3本の必要量合計", parameterAsset.TotalRequiredCharge);
            EditorGUILayout.FloatField("移動中：全ゲージ満タンまで（秒）", parameterAsset.MovingStartChargeTime);
            EditorGUILayout.FloatField("停止中：全ゲージ満タンまで（秒）", parameterAsset.StationaryStartChargeTime);
            EditorGUILayout.FloatField(
                "移動中開始：最低チャージ時間（秒）",
                parameterAsset.MovingStartChargeTime * parameterAsset.MinBoostChargeRate);
            EditorGUILayout.FloatField(
                "停止中開始：最低チャージ時間（秒）",
                parameterAsset.StationaryStartChargeTime * parameterAsset.MinBoostChargeRate);
        }

        EditorGUILayout.HelpBox(
            "移動中は、チャージボタン押下時から実際の移動方向が「方向固定前の自由旋回角度」以上変化した場合のみチャージを開始できます。" +
            "進行方向入力・無入力・逆入力は、それぞれ個別の旋回倍率で調整できます。" +
            "逆入力でも最初に決めた旋回方向を維持し、実際の移動方向だけを設定角度だけ外側へ傾けます。" +
            "ターゲット中は左右入力を使用せず、前入力・無入力・後ろ入力で旋回倍率だけを変更します。",
            MessageType.Info);
    }

    /// <summary>指定したフィールドを日本語ラベルと説明付きで描画します。</summary>
    private void DrawParameter(string propertyName, string label, string tooltip)
    {
        SerializedProperty property = serializedObject.FindProperty(propertyName);
        if (property == null)
        {
            return;
        }

        EditorGUILayout.PropertyField(
            property,
            new GUIContent(label, tooltip));
    }
}

#endif
