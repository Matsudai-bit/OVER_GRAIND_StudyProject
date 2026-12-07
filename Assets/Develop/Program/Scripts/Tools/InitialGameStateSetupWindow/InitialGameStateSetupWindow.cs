#if UNITY_EDITOR

using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// ゲーム進行状態とボスの初期フェーズを一括設定するEditorWindowです。
/// </summary>
public sealed class InitialGameStateSetupWindow : EditorWindow
{
    private const float WINDOW_MIN_WIDTH = 520.0f;
    private const float WINDOW_MIN_HEIGHT = 520.0f;

    private const string INITIAL_GAME_FLOW_PROPERTY_NAME = "m_initialState";
    private const string INITIAL_BOSS_PHASE_PROPERTY_NAME = "m_initialPhase";

    // 検索範囲
    private Transform m_searchRoot;

    // ゲーム進行設定
    private GameFlowStateType m_gameFlowState = GameFlowStateType.INTRO;

    // ボス初期フェーズ設定
    private BossPhaseID m_bossPhase = BossPhaseID.PHASE_1;

    // 検索済みコンポーネント
    private readonly List<GameFlowController> m_gameFlowControllers = new();
    private readonly List<BossPhaseController> m_bossPhaseControllers = new();

    // スクロール位置
    private Vector2 m_scrollPosition;

    /// <summary>
    /// 初期状態設定ウィンドウを開きます。
    /// </summary>
    [MenuItem("Tools/Game/Initial Game State Setup")]
    public static void ShowWindow()
    {
        InitialGameStateSetupWindow window =
            GetWindow<InitialGameStateSetupWindow>(
                "初期状態一括設定");

        window.minSize =
            new Vector2(
                WINDOW_MIN_WIDTH,
                WINDOW_MIN_HEIGHT);

        window.RefreshTargets();
    }

    private void OnEnable()
    {
        RefreshTargets();
    }

    private void OnGUI()
    {
        m_scrollPosition =
            EditorGUILayout.BeginScrollView(
                m_scrollPosition);

        DrawHeader();

        EditorGUILayout.Space(8.0f);

        DrawSearchSection();

        EditorGUILayout.Space(12.0f);

        DrawGameFlowSection();

        EditorGUILayout.Space(12.0f);

        DrawBossPhaseSection();

        EditorGUILayout.Space(16.0f);

        DrawApplySection();

        EditorGUILayout.Space(16.0f);

        DrawTargetList();

        EditorGUILayout.EndScrollView();
    }

    /// <summary>
    /// ウィンドウ上部の説明を表示します。
    /// </summary>
    private void DrawHeader()
    {
        EditorGUILayout.LabelField(
            "ゲーム初期状態 一括設定",
            EditorStyles.boldLabel);

        EditorGUILayout.HelpBox(
            "ゲーム開始時の進行状態と、ボスの初期フェーズをまとめて設定します。\n" +
            "実行時の状態ではなく、Scene上に保存される初期設定を書き換えます。",
            MessageType.Info);
    }

    /// <summary>
    /// 検索対象設定を表示します。
    /// </summary>
    private void DrawSearchSection()
    {
        EditorGUILayout.BeginVertical(
            EditorStyles.helpBox);

        EditorGUILayout.LabelField(
            "1. 対象を検索",
            EditorStyles.boldLabel);

        EditorGUILayout.Space(4.0f);

        EditorGUI.BeginChangeCheck();

        m_searchRoot =
            (Transform)EditorGUILayout.ObjectField(
                "検索ルート",
                m_searchRoot,
                typeof(Transform),
                true);

        if (EditorGUI.EndChangeCheck())
        {
            RefreshTargets();
        }

        EditorGUILayout.HelpBox(
            m_searchRoot == null
                ? "検索ルート未指定：現在開いているScene全体から検索します。"
                : "指定したGameObject以下の階層だけを検索します。",
            MessageType.None);

        if (GUILayout.Button(
                "対象を再検索",
                GUILayout.Height(28.0f)))
        {
            RefreshTargets();
        }

        EditorGUILayout.Space(4.0f);

        EditorGUILayout.LabelField(
            $"GameFlowController : {m_gameFlowControllers.Count} 件");

        EditorGUILayout.LabelField(
            $"BossPhaseController : {m_bossPhaseControllers.Count} 件");

        EditorGUILayout.EndVertical();
    }

    /// <summary>
    /// ゲーム進行初期状態の設定を表示します。
    /// </summary>
    private void DrawGameFlowSection()
    {
        EditorGUILayout.BeginVertical(
            EditorStyles.helpBox);

        EditorGUILayout.LabelField(
            "2. ゲーム進行の初期状態",
            EditorStyles.boldLabel);

        EditorGUILayout.Space(4.0f);

        m_gameFlowState =
            (GameFlowStateType)EditorGUILayout.EnumPopup(
                "初期状態",
                m_gameFlowState);

        if (m_gameFlowState == GameFlowStateType.NONE)
        {
            EditorGUILayout.HelpBox(
                "GameFlowControllerでは NONE を初期状態に指定できません。",
                MessageType.Error);
        }

        using (new EditorGUI.DisabledScope(
                   m_gameFlowControllers.Count == 0 ||
                   m_gameFlowState == GameFlowStateType.NONE))
        {
            if (GUILayout.Button(
                    "ゲーム進行だけ適用",
                    GUILayout.Height(28.0f)))
            {
                ApplyGameFlowState();
            }
        }

        EditorGUILayout.EndVertical();
    }

    /// <summary>
    /// ボス初期フェーズ設定を表示します。
    /// </summary>
    private void DrawBossPhaseSection()
    {
        EditorGUILayout.BeginVertical(
            EditorStyles.helpBox);

        EditorGUILayout.LabelField(
            "3. ボスの初期フェーズ",
            EditorStyles.boldLabel);

        EditorGUILayout.Space(4.0f);

        m_bossPhase =
            (BossPhaseID)EditorGUILayout.EnumPopup(
                "初期フェーズ",
                m_bossPhase);

        EditorGUILayout.HelpBox(
            $"検索対象のBossPhaseController {m_bossPhaseControllers.Count} 件すべてに、" +
            $"同じ初期フェーズ「{m_bossPhase}」を設定します。",
            MessageType.None);

        using (new EditorGUI.DisabledScope(
                   m_bossPhaseControllers.Count == 0))
        {
            if (GUILayout.Button(
                    "ボス初期フェーズだけ適用",
                    GUILayout.Height(28.0f)))
            {
                ApplyBossPhase();
            }
        }

        EditorGUILayout.EndVertical();
    }

    /// <summary>
    /// 一括適用操作を表示します。
    /// </summary>
    private void DrawApplySection()
    {
        EditorGUILayout.BeginVertical(
            EditorStyles.helpBox);

        EditorGUILayout.LabelField(
            "4. 一括適用",
            EditorStyles.boldLabel);

        bool canApply =
            m_gameFlowControllers.Count > 0 &&
            m_bossPhaseControllers.Count > 0 &&
            m_gameFlowState != GameFlowStateType.NONE;

        using (new EditorGUI.DisabledScope(!canApply))
        {
            GUIStyle buttonStyle =
                new GUIStyle(GUI.skin.button)
                {
                    fontStyle = FontStyle.Bold,
                    fontSize = 13
                };

            if (GUILayout.Button(
                    "ゲーム進行 + ボス初期フェーズを一括適用",
                    buttonStyle,
                    GUILayout.Height(38.0f)))
            {
                ApplyAll();
            }
        }

        if (!canApply)
        {
            EditorGUILayout.HelpBox(
                "一括適用にはGameFlowControllerとBossPhaseControllerの両方が必要です。",
                MessageType.Warning);
        }

        EditorGUILayout.EndVertical();
    }

    /// <summary>
    /// 検出した対象一覧を表示します。
    /// </summary>
    private void DrawTargetList()
    {
        EditorGUILayout.LabelField(
            "検出対象一覧",
            EditorStyles.boldLabel);

        DrawGameFlowControllerList();

        EditorGUILayout.Space(6.0f);

        DrawBossPhaseControllerList();
    }

    /// <summary>
    /// 検出したGameFlowController一覧を表示します。
    /// </summary>
    private void DrawGameFlowControllerList()
    {
        EditorGUILayout.BeginVertical(
            EditorStyles.helpBox);

        EditorGUILayout.LabelField(
            $"GameFlowController ({m_gameFlowControllers.Count})",
            EditorStyles.boldLabel);

        if (m_gameFlowControllers.Count == 0)
        {
            EditorGUILayout.LabelField(
                "対象なし",
                EditorStyles.miniLabel);

            EditorGUILayout.EndVertical();
            return;
        }

        foreach (GameFlowController controller
                 in m_gameFlowControllers)
        {
            if (controller == null)
            {
                continue;
            }

            EditorGUILayout.BeginHorizontal();

            EditorGUILayout.ObjectField(
                controller,
                typeof(GameFlowController),
                true);

            if (GUILayout.Button(
                    "選択",
                    GUILayout.Width(52.0f)))
            {
                Selection.activeObject =
                    controller.gameObject;

                EditorGUIUtility.PingObject(
                    controller.gameObject);
            }

            EditorGUILayout.EndHorizontal();

            DrawCurrentSerializedEnumValue(
                controller,
                INITIAL_GAME_FLOW_PROPERTY_NAME,
                "現在の初期状態");
        }

        EditorGUILayout.EndVertical();
    }

    /// <summary>
    /// 検出したBossPhaseController一覧を表示します。
    /// </summary>
    private void DrawBossPhaseControllerList()
    {
        EditorGUILayout.BeginVertical(
            EditorStyles.helpBox);

        EditorGUILayout.LabelField(
            $"BossPhaseController ({m_bossPhaseControllers.Count})",
            EditorStyles.boldLabel);

        if (m_bossPhaseControllers.Count == 0)
        {
            EditorGUILayout.LabelField(
                "対象なし",
                EditorStyles.miniLabel);

            EditorGUILayout.EndVertical();
            return;
        }

        foreach (BossPhaseController controller
                 in m_bossPhaseControllers)
        {
            if (controller == null)
            {
                continue;
            }

            EditorGUILayout.BeginHorizontal();

            EditorGUILayout.ObjectField(
                controller,
                typeof(BossPhaseController),
                true);

            if (GUILayout.Button(
                    "選択",
                    GUILayout.Width(52.0f)))
            {
                Selection.activeObject =
                    controller.gameObject;

                EditorGUIUtility.PingObject(
                    controller.gameObject);
            }

            EditorGUILayout.EndHorizontal();

            DrawCurrentSerializedEnumValue(
                controller,
                INITIAL_BOSS_PHASE_PROPERTY_NAME,
                "現在の初期フェーズ");
        }

        EditorGUILayout.EndVertical();
    }

    /// <summary>
    /// SerializedPropertyから現在のenum値を表示します。
    /// </summary>
    private static void DrawCurrentSerializedEnumValue(
        Object target,
        string propertyName,
        string label)
    {
        SerializedObject serializedObject =
            new SerializedObject(target);

        SerializedProperty property =
            serializedObject.FindProperty(
                propertyName);

        if (property == null)
        {
            EditorGUILayout.LabelField(
                label,
                "取得失敗");

            return;
        }

        string valueName =
            GetEnumDisplayName(property);

        EditorGUILayout.LabelField(
            label,
            valueName,
            EditorStyles.miniLabel);
    }

    /// <summary>
    /// enum SerializedPropertyの現在値名を取得します。
    /// </summary>
    private static string GetEnumDisplayName(
        SerializedProperty property)
    {
        if (property.propertyType !=
            SerializedPropertyType.Enum)
        {
            return "-";
        }

        if (property.enumValueIndex < 0 ||
            property.enumValueIndex >=
            property.enumDisplayNames.Length)
        {
            return property.intValue.ToString();
        }

        return property.enumDisplayNames[
            property.enumValueIndex];
    }

    /// <summary>
    /// 検索条件に応じて対象コンポーネントを再取得します。
    /// </summary>
    private void RefreshTargets()
    {
        m_gameFlowControllers.Clear();
        m_bossPhaseControllers.Clear();

        if (m_searchRoot != null)
        {
            m_gameFlowControllers.AddRange(
                m_searchRoot.GetComponentsInChildren<GameFlowController>(
                    true));

            m_bossPhaseControllers.AddRange(
                m_searchRoot.GetComponentsInChildren<BossPhaseController>(
                    true));

            Repaint();
            return;
        }

        GameFlowController[] gameFlowControllers =
            Object.FindObjectsByType<GameFlowController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

        BossPhaseController[] bossPhaseControllers =
            Object.FindObjectsByType<BossPhaseController>(
                FindObjectsInactive.Include,
                FindObjectsSortMode.None);

        foreach (GameFlowController controller
                 in gameFlowControllers)
        {
            if (IsSceneObject(controller))
            {
                m_gameFlowControllers.Add(
                    controller);
            }
        }

        foreach (BossPhaseController controller
                 in bossPhaseControllers)
        {
            if (IsSceneObject(controller))
            {
                m_bossPhaseControllers.Add(
                    controller);
            }
        }

        Repaint();
    }

    /// <summary>
    /// Scene上に存在するオブジェクトか確認します。
    /// </summary>
    private static bool IsSceneObject(
        Component component)
    {
        return component != null &&
               component.gameObject.scene.IsValid();
    }

    /// <summary>
    /// ゲーム進行初期状態を対象すべてへ適用します。
    /// </summary>
    private void ApplyGameFlowState()
    {
        if (m_gameFlowState ==
            GameFlowStateType.NONE)
        {
            Debug.LogError(
                $"[{nameof(InitialGameStateSetupWindow)}] " +
                "ゲーム進行の初期状態にNONEは指定できません。");

            return;
        }

        int appliedCount = 0;

        foreach (GameFlowController controller
                 in m_gameFlowControllers)
        {
            if (controller == null)
            {
                continue;
            }

            Undo.RecordObject(
                controller,
                "Set Initial Game Flow State");

            SerializedObject serializedObject =
                new SerializedObject(controller);

            SerializedProperty property =
                serializedObject.FindProperty(
                    INITIAL_GAME_FLOW_PROPERTY_NAME);

            if (property == null)
            {
                Debug.LogWarning(
                    $"[{nameof(InitialGameStateSetupWindow)}] " +
                    $"{controller.name} の " +
                    $"{INITIAL_GAME_FLOW_PROPERTY_NAME} が見つかりません。",
                    controller);

                continue;
            }

            property.intValue =
                (int)m_gameFlowState;

            serializedObject.ApplyModifiedProperties();

            EditorUtility.SetDirty(
                controller);

            appliedCount++;
        }

        SaveSceneChanges();

        Debug.Log(
            $"[{nameof(InitialGameStateSetupWindow)}] " +
            $"ゲーム進行初期状態を {appliedCount} 件に適用しました。 " +
            $"State: {m_gameFlowState}");
    }

    /// <summary>
    /// ボス初期フェーズを対象すべてへ適用します。
    /// </summary>
    private void ApplyBossPhase()
    {
        int appliedCount = 0;

        foreach (BossPhaseController controller
                 in m_bossPhaseControllers)
        {
            if (controller == null)
            {
                continue;
            }

            Undo.RecordObject(
                controller,
                "Set Initial Boss Phase");

            SerializedObject serializedObject =
                new SerializedObject(controller);

            SerializedProperty property =
                serializedObject.FindProperty(
                    INITIAL_BOSS_PHASE_PROPERTY_NAME);

            if (property == null)
            {
                Debug.LogWarning(
                    $"[{nameof(InitialGameStateSetupWindow)}] " +
                    $"{controller.name} の " +
                    $"{INITIAL_BOSS_PHASE_PROPERTY_NAME} が見つかりません。",
                    controller);

                continue;
            }

            property.intValue =
                (int)m_bossPhase;

            serializedObject.ApplyModifiedProperties();

            EditorUtility.SetDirty(
                controller);

            appliedCount++;
        }

        SaveSceneChanges();

        Debug.Log(
            $"[{nameof(InitialGameStateSetupWindow)}] " +
            $"ボス初期フェーズを {appliedCount} 件に適用しました。 " +
            $"Phase: {m_bossPhase}");
    }

    /// <summary>
    /// ゲーム進行状態とボス初期フェーズをまとめて適用します。
    /// </summary>
    private void ApplyAll()
    {
        ApplyGameFlowState();
        ApplyBossPhase();

        Debug.Log(
            $"[{nameof(InitialGameStateSetupWindow)}] " +
            "ゲーム初期状態の一括設定が完了しました。");
    }

    /// <summary>
    /// 編集中Sceneを変更済みとして記録します。
    /// </summary>
    private static void SaveSceneChanges()
    {
        if (Application.isPlaying)
        {
            return;
        }

        EditorSceneManager.MarkAllScenesDirty();
    }
}

#endif
