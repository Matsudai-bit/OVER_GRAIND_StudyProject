using UnityEditor;
using UnityEngine;

/// <summary>
/// PlayerAnimationPresenterParameterAssetのInspectorを描画します。
/// </summary>
[CustomEditor(typeof(PlayerAnimationPresenterParameterAsset))]
public sealed class PlayerAnimationPresenterParameterAssetEditor : Editor
{
    private const float SECTION_SPACE = 10.0f;

    private SerializedProperty m_moveSpeedDampTimeProperty;
    private SerializedProperty m_brakeAnimationMinimumSpeedProperty;
    private SerializedProperty m_brakeAnimationDecelerationThresholdProperty;
    private SerializedProperty m_brakeAnimationDirectionDotThresholdProperty;

    private void OnEnable()
    {
        m_moveSpeedDampTimeProperty =
            serializedObject.FindProperty("m_moveSpeedDampTime");

        m_brakeAnimationMinimumSpeedProperty =
            serializedObject.FindProperty("m_brakeAnimationMinimumSpeed");

        m_brakeAnimationDecelerationThresholdProperty =
            serializedObject.FindProperty("m_brakeAnimationDecelerationThreshold");

        m_brakeAnimationDirectionDotThresholdProperty =
            serializedObject.FindProperty("m_brakeAnimationDirectionDotThreshold");
    }

    public override void OnInspectorGUI()
    {
        serializedObject.Update();

        EditorGUILayout.HelpBox(
            "Animatorへ反映する表示用パラメータです。\n" +
            "ブレーキは「速度」「減速度」「逆入力方向」の3条件で判定します。",
            MessageType.Info);

        EditorGUILayout.Space(SECTION_SPACE);
        DrawMovementSection();

        EditorGUILayout.Space(SECTION_SPACE);
        DrawBrakeSection();

        serializedObject.ApplyModifiedProperties();
    }

    private void DrawMovementSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.LabelField(
            "移動アニメーション",
            EditorStyles.boldLabel);

        EditorGUILayout.PropertyField(
            m_moveSpeedDampTimeProperty,
            new GUIContent(
                "移動速度 補間時間",
                "MoveSpeedのAnimator反映を滑らかにする時間です。"));

        EditorGUILayout.HelpBox(
            "小さいほど素早く追従し、大きいほど滑らかに変化します。",
            MessageType.None);

        EditorGUILayout.EndVertical();
    }

    private void DrawBrakeSection()
    {
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);

        EditorGUILayout.LabelField(
            "ブレーキアニメーション",
            EditorStyles.boldLabel);

        EditorGUILayout.HelpBox(
            "以下の3条件をすべて満たした場合にブレーキアニメーションを再生します。\n" +
            "1. 一定以上の速度で移動している\n" +
            "2. 一定以上の減速度が発生している\n" +
            "3. 進行方向に対して十分な逆入力がある",
            MessageType.Info);

        EditorGUILayout.Space(4.0f);
        DrawMinimumSpeed();

        EditorGUILayout.Space(4.0f);
        DrawDecelerationThreshold();

        EditorGUILayout.Space(4.0f);
        DrawDirectionThreshold();

        EditorGUILayout.Space(6.0f);
        DrawSummary();

        EditorGUILayout.EndVertical();
    }

    private void DrawMinimumSpeed()
    {
        EditorGUILayout.LabelField(
            "① 速度条件",
            EditorStyles.boldLabel);

        EditorGUILayout.PropertyField(
            m_brakeAnimationMinimumSpeedProperty,
            new GUIContent(
                "最低移動速度",
                "この速度未満ではブレーキアニメーションを再生しません。"));

        EditorGUILayout.HelpBox(
            "小さくする：低速でも発生しやすい\n" +
            "大きくする：高速時のみ発生しやすい",
            MessageType.None);
    }

    private void DrawDecelerationThreshold()
    {
        EditorGUILayout.LabelField(
            "② 減速度条件",
            EditorStyles.boldLabel);

        EditorGUILayout.PropertyField(
            m_brakeAnimationDecelerationThresholdProperty,
            new GUIContent(
                "開始減速度",
                "1秒あたりにどれだけ水平速度が低下したらブレーキ扱いにするかです。"));

        EditorGUILayout.HelpBox(
            "小さくする：軽い減速でも反応\n" +
            "大きくする：強い減速時だけ反応",
            MessageType.None);
    }

    private void DrawDirectionThreshold()
    {
        EditorGUILayout.LabelField(
            "③ 逆入力方向条件",
            EditorStyles.boldLabel);

        float value =
            EditorGUILayout.Slider(
                new GUIContent(
                    "逆入力判定",
                    "現在の進行方向と入力方向のDot積です。"),
                m_brakeAnimationDirectionDotThresholdProperty.floatValue,
                -1.0f,
                0.0f);

        m_brakeAnimationDirectionDotThresholdProperty.floatValue = value;

        EditorGUILayout.HelpBox(
            "-1.0：ほぼ真逆のみ\n" +
            "-0.5：120度以上\n" +
            " 0.0：90度を超えた入力すべて\n\n" +
            "初期値 -0.3 は、真横より少し逆側へ入った段階から反応する設定です。",
            MessageType.None);
    }

    private void DrawSummary()
    {
        float minimumSpeed =
            Mathf.Max(
                0.0f,
                m_brakeAnimationMinimumSpeedProperty.floatValue);

        float deceleration =
            Mathf.Max(
                0.0f,
                m_brakeAnimationDecelerationThresholdProperty.floatValue);

        float directionDot =
            Mathf.Clamp(
                m_brakeAnimationDirectionDotThresholdProperty.floatValue,
                -1.0f,
                0.0f);

        EditorGUILayout.LabelField(
            "現在の判定条件",
            EditorStyles.boldLabel);

        EditorGUILayout.HelpBox(
            $"水平速度 >= {minimumSpeed:F2}\n" +
            $"減速度 >= {deceleration:F2}\n" +
            $"方向Dot <= {directionDot:F2}\n\n" +
            "上記をすべて満たした時に IsBraking = true とする想定です。",
            MessageType.None);
    }
}
