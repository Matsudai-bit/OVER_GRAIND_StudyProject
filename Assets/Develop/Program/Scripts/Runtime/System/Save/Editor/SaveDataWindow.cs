using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// SaveDataの編集・JSON操作を行うEditorWindowです。
/// </summary>
public sealed class SaveDataWindow : EditorWindow
{
    private const string SAVE_FILE_NAME_EDITOR_PREFS_KEY =
        "SaveDataWindow.SaveFileName";

    private const string AUTO_OPEN_EXPLORER_EDITOR_PREFS_KEY =
        "SaveDataWindow.AutoOpenExplorer";

    private const float WINDOW_MIN_WIDTH = 520.0f;
    private const float WINDOW_MIN_HEIGHT = 620.0f;
    private const float PRIMARY_BUTTON_HEIGHT = 36.0f;
    private const float SECONDARY_BUTTON_HEIGHT = 28.0f;

    private static readonly Color TARGET_SECTION_COLOR =
        new Color(0.22f, 0.45f, 0.75f, 1.0f);

    private static readonly Color DATA_SECTION_COLOR =
        new Color(0.20f, 0.58f, 0.50f, 1.0f);

    private static readonly Color FILE_SECTION_COLOR =
        new Color(0.28f, 0.62f, 0.32f, 1.0f);

    private static readonly Color UTILITY_SECTION_COLOR =
        new Color(0.75f, 0.48f, 0.18f, 1.0f);

    private static readonly Color DANGER_BUTTON_COLOR =
        new Color(0.80f, 0.32f, 0.32f, 1.0f);

    private static readonly Color SAVE_BUTTON_COLOR =
        new Color(0.32f, 0.70f, 0.38f, 1.0f);

    private static readonly Color LOAD_BUTTON_COLOR =
        new Color(0.34f, 0.56f, 0.82f, 1.0f);

    // 編集対象
    private SaveData m_targetData;

    // SerializedObject
    private SerializedObject m_serializedTarget;

    // 操作対象のJSONファイル名
    private string m_saveFileName =
        SaveSystem.DEFAULT_SAVE_FILE_NAME;

    // JSON保存後に保存先をExplorerで開くか
    private bool m_autoOpenExplorerAfterSave = true;

    // ウィンドウ全体のスクロール位置
    private Vector2 m_scrollPosition;

    // 最後に実行した操作の結果表示
    private string m_statusMessage = string.Empty;
    private MessageType m_statusMessageType = MessageType.None;

    [MenuItem("Tools/Save Data Tool")]
    public static void ShowWindow()
    {
        SaveDataWindow window =
            GetWindow<SaveDataWindow>("セーブデータ管理");

        window.minSize =
            new Vector2(
                WINDOW_MIN_WIDTH,
                WINDOW_MIN_HEIGHT);
    }

    private void OnEnable()
    {
        m_saveFileName = EditorPrefs.GetString(
            SAVE_FILE_NAME_EDITOR_PREFS_KEY,
            SaveSystem.DEFAULT_SAVE_FILE_NAME);

        m_autoOpenExplorerAfterSave = EditorPrefs.GetBool(
            AUTO_OPEN_EXPLORER_EDITOR_PREFS_KEY,
            true);
    }

    private void OnDisable()
    {
        EditorPrefs.SetString(
            SAVE_FILE_NAME_EDITOR_PREFS_KEY,
            m_saveFileName);

        EditorPrefs.SetBool(
            AUTO_OPEN_EXPLORER_EDITOR_PREFS_KEY,
            m_autoOpenExplorerAfterSave);
    }

    private void OnGUI()
    {
        m_scrollPosition = EditorGUILayout.BeginScrollView(
            m_scrollPosition);

        EditorGUILayout.Space(8.0f);

        DrawWindowDescription();

        EditorGUILayout.Space(8.0f);

        DrawTargetSection();

        EditorGUILayout.Space(10.0f);

        if (m_targetData == null)
        {
            EditorGUILayout.HelpBox(
                "最初に編集するSaveDataを指定してください。\n" +
                "Play中であれば「実行中のSaveDataを取得」から自動取得できます。",
                MessageType.Info);

            DrawStatusMessage();

            EditorGUILayout.EndScrollView();
            return;
        }

        DrawSaveDataSection();

        EditorGUILayout.Space(10.0f);

        DrawFileSection();

        EditorGUILayout.Space(10.0f);

        DrawUtilitySection();

        DrawStatusMessage();

        EditorGUILayout.Space(12.0f);

        EditorGUILayout.EndScrollView();
    }

    /// <summary>
    /// ウィンドウ上部の概要を表示します。
    /// </summary>
    private void DrawWindowDescription()
    {
        EditorGUILayout.LabelField(
            "SaveData Editor",
            EditorStyles.largeLabel);

        EditorGUILayout.LabelField(
            "SaveDataの内容編集、JSONへの保存・読込、デバッグ操作をまとめて行います。",
            EditorStyles.wordWrappedMiniLabel);
    }

    /// <summary>
    /// 編集対象選択を表示します。
    /// </summary>
    private void DrawTargetSection()
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            DrawSectionHeader(
                "1. 編集対象",
                "編集するSaveDataを選択します。",
                TARGET_SECTION_COLOR);

            EditorGUI.BeginChangeCheck();

            SaveData targetData =
                (SaveData)EditorGUILayout.ObjectField(
                    "SaveData",
                    m_targetData,
                    typeof(SaveData),
                    true);

            if (EditorGUI.EndChangeCheck())
            {
                SetTargetData(targetData);
                SetStatus(
                    targetData != null
                        ? "編集対象のSaveDataを変更しました。"
                        : "編集対象を解除しました。",
                    MessageType.Info);
            }

            EditorGUILayout.Space(4.0f);

            using (new EditorGUI.DisabledScope(
                !EditorApplication.isPlaying))
            {
                if (GUILayout.Button(
                    "Play中のSaveDataを取得",
                    GUILayout.Height(SECONDARY_BUTTON_HEIGHT)))
                {
                    FindRuntimeSaveData();
                }
            }

            if (!EditorApplication.isPlaying)
            {
                EditorGUILayout.LabelField(
                    "※ Play中のみランタイムデータを取得できます。",
                    EditorStyles.miniLabel);
            }
        }
    }

    /// <summary>
    /// SaveDataの編集項目を表示します。
    /// </summary>
    private void DrawSaveDataSection()
    {
        if (m_serializedTarget == null)
        {
            m_serializedTarget =
                new SerializedObject(m_targetData);
        }

        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            DrawSectionHeader(
                "2. セーブデータ編集",
                "Progress / Settings の内容を直接編集します。",
                DATA_SECTION_COLOR);

            m_serializedTarget.Update();

            using (new EditorGUI.DisabledScope(true))
            {
                EditorGUILayout.IntField(
                    "データバージョン",
                    m_targetData.Version);
            }

            EditorGUILayout.Space(4.0f);

            SerializedProperty progressProperty =
                m_serializedTarget.FindProperty("m_progress");

            SerializedProperty settingsProperty =
                m_serializedTarget.FindProperty("m_settings");

            if (progressProperty != null)
            {
                EditorGUILayout.PropertyField(
                    progressProperty,
                    true);
            }

            if (settingsProperty != null)
            {
                EditorGUILayout.PropertyField(
                    settingsProperty,
                    true);
            }

            if (m_serializedTarget.ApplyModifiedProperties())
            {
                EditorUtility.SetDirty(m_targetData);
            }
        }
    }

    /// <summary>
    /// JSONファイル操作を表示します。
    /// </summary>
    private void DrawFileSection()
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            DrawSectionHeader(
                "3. JSONファイル操作",
                "現在のSaveDataをJSONへ保存、または既存JSONを読み込みます。",
                FILE_SECTION_COLOR);

            m_saveFileName =
                EditorGUILayout.TextField(
                    "ファイル名",
                    m_saveFileName);

            string path =
                SaveSystem.GetFilePath(m_saveFileName);

            bool fileExists =
                File.Exists(path);

            EditorGUILayout.Space(2.0f);

            EditorGUILayout.BeginHorizontal();

            EditorGUILayout.LabelField(
                "JSON状態",
                GUILayout.Width(EditorGUIUtility.labelWidth));

            GUIStyle statusStyle =
                new GUIStyle(EditorStyles.boldLabel)
                {
                    normal =
                    {
                        textColor = fileExists
                            ? new Color(0.30f, 0.72f, 0.35f)
                            : new Color(0.85f, 0.55f, 0.20f)
                    }
                };

            EditorGUILayout.LabelField(
                fileExists
                    ? "● 保存済みファイルあり"
                    : "● 保存済みファイルなし",
                statusStyle);

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.HelpBox(
                $"保存先\n{path}",
                MessageType.None);

            EditorGUILayout.Space(4.0f);

            EditorGUILayout.BeginHorizontal();

            if (DrawColoredButton(
                "JSONへ保存",
                SAVE_BUTTON_COLOR,
                PRIMARY_BUTTON_HEIGHT))
            {
                SaveToJson();
            }

            using (new EditorGUI.DisabledScope(!fileExists))
            {
                if (DrawColoredButton(
                    "JSONからロード",
                    LOAD_BUTTON_COLOR,
                    PRIMARY_BUTTON_HEIGHT))
                {
                    LoadFromJson();
                }
            }

            EditorGUILayout.EndHorizontal();

            EditorGUILayout.Space(4.0f);

            if (GUILayout.Button(
                fileExists
                    ? "JSONファイルをExplorerで表示"
                    : "保存先フォルダをExplorerで開く",
                GUILayout.Height(SECONDARY_BUTTON_HEIGHT)))
            {
                OpenSaveLocation();
            }

            m_autoOpenExplorerAfterSave =
                EditorGUILayout.ToggleLeft(
                    "JSON保存後に自動でExplorerを開く",
                    m_autoOpenExplorerAfterSave);
        }
    }

    /// <summary>
    /// デバッグ用操作を表示します。
    /// </summary>
    private void DrawUtilitySection()
    {
        using (new EditorGUILayout.VerticalScope(EditorStyles.helpBox))
        {
            DrawSectionHeader(
                "4. デバッグ・初期化",
                "データを初期状態へ戻す操作やJSON削除を行います。",
                UTILITY_SECTION_COLOR);

            EditorGUILayout.HelpBox(
                "このセクションの操作はデータを失う可能性があります。",
                MessageType.Warning);

            if (GUILayout.Button(
                "SaveDataをコード上の初期値へリセット",
                GUILayout.Height(SECONDARY_BUTTON_HEIGHT)))
            {
                ResetTargetData();
            }

            string path =
                SaveSystem.GetFilePath(m_saveFileName);

            using (new EditorGUI.DisabledScope(!File.Exists(path)))
            {
                if (DrawColoredButton(
                    "JSONセーブデータを削除",
                    DANGER_BUTTON_COLOR,
                    SECONDARY_BUTTON_HEIGHT))
                {
                    DeleteJson();
                }
            }
        }
    }

    /// <summary>
    /// セクション見出しを描画します。
    /// </summary>
    private static void DrawSectionHeader(
        string title,
        string description,
        Color color)
    {
        Rect headerRect =
            EditorGUILayout.GetControlRect(
                false,
                26.0f);

        EditorGUI.DrawRect(
            headerRect,
            color);

        GUIStyle titleStyle =
            new GUIStyle(EditorStyles.boldLabel)
            {
                alignment = TextAnchor.MiddleLeft,
                normal =
                {
                    textColor = Color.white
                }
            };

        Rect titleRect =
            new Rect(
                headerRect.x + 8.0f,
                headerRect.y,
                headerRect.width - 16.0f,
                headerRect.height);

        EditorGUI.LabelField(
            titleRect,
            title,
            titleStyle);

        EditorGUILayout.Space(4.0f);

        EditorGUILayout.LabelField(
            description,
            EditorStyles.wordWrappedMiniLabel);

        EditorGUILayout.Space(4.0f);
    }

    /// <summary>
    /// 背景色付きボタンを描画します。
    /// </summary>
    private static bool DrawColoredButton(
        string label,
        Color color,
        float height)
    {
        Color previousColor =
            GUI.backgroundColor;

        GUI.backgroundColor =
            color;

        bool result =
            GUILayout.Button(
                label,
                GUILayout.Height(height));

        GUI.backgroundColor =
            previousColor;

        return result;
    }

    /// <summary>
    /// 最後に実行した操作の結果を表示します。
    /// </summary>
    private void DrawStatusMessage()
    {
        if (string.IsNullOrEmpty(m_statusMessage))
        {
            return;
        }

        EditorGUILayout.Space(10.0f);

        EditorGUILayout.HelpBox(
            m_statusMessage,
            m_statusMessageType);
    }

    /// <summary>
    /// 操作結果メッセージを設定します。
    /// </summary>
    private void SetStatus(
        string message,
        MessageType messageType)
    {
        m_statusMessage = message;
        m_statusMessageType = messageType;
        Repaint();
    }

    /// <summary>
    /// 編集対象を変更します。
    /// </summary>
    private void SetTargetData(SaveData targetData)
    {
        m_targetData = targetData;

        m_serializedTarget =
            m_targetData != null
                ? new SerializedObject(m_targetData)
                : null;
    }

    /// <summary>
    /// Play中のSaveDataControllerから現在データを取得します。
    /// </summary>
    private void FindRuntimeSaveData()
    {
        SaveDataController controller =
            Object.FindFirstObjectByType<SaveDataController>();

        if (controller == null)
        {
            Debug.LogWarning(
                "[SaveDataWindow] SaveDataControllerが見つかりません。");

            SetStatus(
                "SaveDataControllerが見つかりませんでした。",
                MessageType.Warning);

            return;
        }

        if (controller.CurrentData == null)
        {
            Debug.LogWarning(
                "[SaveDataWindow] ランタイムSaveDataが存在しません。");

            SetStatus(
                "ランタイムSaveDataが存在しません。",
                MessageType.Warning);

            return;
        }

        SetTargetData(
            controller.CurrentData);

        m_saveFileName =
            controller.SaveFileName;

        SetStatus(
            "Play中のSaveDataを取得しました。",
            MessageType.Info);
    }

    /// <summary>
    /// 編集対象をJSONへ保存します。
    /// </summary>
    private void SaveToJson()
    {
        if (m_targetData == null)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(m_saveFileName))
        {
            SetStatus(
                "JSONファイル名を入力してください。",
                MessageType.Warning);

            return;
        }

        SaveSystem.TrySave(
            m_targetData,
            m_saveFileName);

        string path =
            SaveSystem.GetFilePath(m_saveFileName);

        if (!File.Exists(path))
        {
            SetStatus(
                "JSON保存後のファイルを確認できませんでした。Consoleも確認してください。",
                MessageType.Warning);

            return;
        }

        SetStatus(
            $"JSONへ保存しました。\n{path}",
            MessageType.Info);

        if (m_autoOpenExplorerAfterSave)
        {
            OpenSaveLocation();
        }
    }

    /// <summary>
    /// JSONを編集対象へ読み込みます。
    /// </summary>
    private void LoadFromJson()
    {
        if (m_targetData == null)
        {
            return;
        }

        Undo.RecordObject(
            m_targetData,
            "Load Save Data");

        if (!SaveSystem.TryLoadOverwrite(
            m_targetData,
            m_saveFileName))
        {
            SetStatus(
                "JSONの読み込みに失敗しました。",
                MessageType.Error);

            return;
        }

        m_targetData.EnsureInitialized();

        EditorUtility.SetDirty(
            m_targetData);

        m_serializedTarget?.Update();

        SavePersistentAssetIfNeeded();

        GUI.FocusControl(null);

        SetStatus(
            "JSONからSaveDataを読み込みました。",
            MessageType.Info);

        Repaint();
    }

    /// <summary>
    /// JSONファイルまたは保存先フォルダをExplorerで開きます。
    /// </summary>
    private void OpenSaveLocation()
    {
        string path =
            SaveSystem.GetFilePath(m_saveFileName);

        if (File.Exists(path))
        {
            EditorUtility.RevealInFinder(path);
            return;
        }

        string directoryPath =
            Path.GetDirectoryName(path);

        if (string.IsNullOrEmpty(directoryPath))
        {
            SetStatus(
                "保存先フォルダを取得できませんでした。",
                MessageType.Warning);

            return;
        }

        if (!Directory.Exists(directoryPath))
        {
            Directory.CreateDirectory(directoryPath);
        }

        EditorUtility.RevealInFinder(directoryPath);
    }

    /// <summary>
    /// 編集対象をコード上の初期値へ戻します。
    /// </summary>
    private void ResetTargetData()
    {
        if (m_targetData == null)
        {
            return;
        }

        bool result = EditorUtility.DisplayDialog(
            "SaveDataリセット",
            "対象のSaveDataをコード上の初期値へ戻しますか？\n\n" +
            "現在編集中の値は失われます。",
            "リセット",
            "キャンセル");

        if (!result)
        {
            return;
        }

        Undo.RecordObject(
            m_targetData,
            "Reset Save Data");

        m_targetData.ResetData();

        EditorUtility.SetDirty(
            m_targetData);

        m_serializedTarget?.Update();

        SavePersistentAssetIfNeeded();

        SetStatus(
            "SaveDataをコード上の初期値へ戻しました。",
            MessageType.Info);

        Repaint();
    }

    /// <summary>
    /// JSONセーブデータを削除します。
    /// </summary>
    private void DeleteJson()
    {
        string path =
            SaveSystem.GetFilePath(m_saveFileName);

        bool result = EditorUtility.DisplayDialog(
            "セーブデータ削除",
            $"以下のJSONセーブデータを削除しますか？\n\n{path}\n\n" +
            "この操作は元に戻せません。",
            "削除",
            "キャンセル");

        if (!result)
        {
            return;
        }

        SaveSystem.TryDelete(
            m_saveFileName);

        if (File.Exists(path))
        {
            SetStatus(
                "JSONセーブデータを削除できませんでした。Consoleも確認してください。",
                MessageType.Warning);

            return;
        }

        SetStatus(
            "JSONセーブデータを削除しました。",
            MessageType.Info);
    }

    /// <summary>
    /// Project上のAssetなら変更を保存します。
    /// </summary>
    private void SavePersistentAssetIfNeeded()
    {
        if (m_targetData == null)
        {
            return;
        }

        if (!EditorUtility.IsPersistent(
            m_targetData))
        {
            return;
        }

        AssetDatabase.SaveAssets();
    }
}
