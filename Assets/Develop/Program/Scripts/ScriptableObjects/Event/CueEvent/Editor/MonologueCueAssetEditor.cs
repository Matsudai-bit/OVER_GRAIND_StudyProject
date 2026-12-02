using System.Globalization;
using UnityEditor;
using UnityEngine;

/// <summary>
/// 独り言Cueのページ編集と入力内容の確認を行います。
/// </summary>
[CustomEditor(typeof(MonologueCueAsset))]
public sealed class MonologueCueAssetEditor : Editor
{
    private const string PAGES_PROPERTY = "m_pages";
    private const string TEXT_PROPERTY = "m_text";
    private const string DURATION_PROPERTY = "m_displayDuration";
    private const float DEFAULT_DISPLAY_DURATION = 2.0f;
    private const float BUTTON_WIDTH = 32.0f;
    private const float REMOVE_BUTTON_WIDTH = 48.0f;
    private const float SECTION_SPACING = 8.0f;
    private const float PREVIEW_WIDTH_PADDING = 64.0f;
    private const float MIN_PREVIEW_HEIGHT = 38.0f;
    private const float GUIDE_HEIGHT = 42.0f;

    // 編集対象のページ一覧
    private SerializedProperty m_pages;

    private void OnEnable()
    {
        m_pages = serializedObject.FindProperty(PAGES_PROPERTY);
    }

    /// <summary>
    /// 独り言専用のInspectorを描画します。
    /// </summary>
    public override void OnInspectorGUI()
    {
        serializedObject.Update();
        if (m_pages == null)
        {
            EditorGUILayout.HelpBox("ページ一覧のプロパティが見つかりません。", MessageType.Error);
            return;
        }

        DrawGuide();
        EditorGUILayout.Space(SECTION_SPACING);
        DrawSectionTitle($"独り言一覧  /  {m_pages.arraySize} 件");
        if (m_pages.arraySize == 0)
        {
            EditorGUILayout.HelpBox("独り言を1件以上追加してください。", MessageType.Error);
        }

        // 各ページの編集領域を表示する。並べ替え・削除時は再描画する
        for (int i = 0; i < m_pages.arraySize; ++i)
        {
            if (DrawPage(i))
            {
                serializedObject.ApplyModifiedProperties();
                return;
            }

            EditorGUILayout.Space(SECTION_SPACING);
        }

        Color previousColor = GUI.backgroundColor;
        GUI.backgroundColor = new Color(0.60f, 0.90f, 0.70f);
        bool addRequested = GUILayout.Button("＋ 独り言を追加");
        GUI.backgroundColor = previousColor;
        if (addRequested)
        {
            AddPage();
        }

        serializedObject.ApplyModifiedProperties();
    }

    /// <summary>
    /// Cueの動作とRich Textの記述方法を表示します。
    /// </summary>
    private void DrawGuide()
    {
        DrawSectionTitle("MONOLOGUE  /  独り言Cue");
        EditorGUILayout.HelpBox(
            "上から順に文字送り・指定秒数表示します。ページ切り替え時は背景を維持します。\n" +
            "表示時間は全文の表示が終わってから計測します。最後のページの後に背景をフェードアウトします。\n" +
            "出現待ち・文字送り速度・フェード時間は共通設定アセットで編集してください。",
            MessageType.Info);

        EditorGUILayout.LabelField("Rich Text 記述ガイド", EditorStyles.boldLabel);
        EditorGUILayout.SelectableLabel(
            "太字：<b>重要</b>\n色：<color=#FF6666>危険</color>\n併用：<b><color=#FFCC44>注意</color></b>",
            EditorStyles.wordWrappedLabel, GUILayout.Height(GUIDE_HEIGHT + EditorGUIUtility.singleLineHeight));
        EditorGUILayout.HelpBox(
            $"1ページ最大 {MonologueCueTextValidator.MAX_LINES} 行 / 1行最大 {MonologueCueTextValidator.MAX_CHARACTERS_PER_LINE} 文字。" +
            "装飾タグは文字数に含みません。対応色は #RRGGBB / #RRGGBBAA です。Enterで改行します。",
            MessageType.None);
    }

    /// <summary>
    /// ページごとの編集、並べ替え、検証結果を表示します。
    /// </summary>
    /// <param name="index">ページ番号（0始まり）。</param>
    /// <returns>true：配列構造が変更された。false：変更なし。</returns>
    private bool DrawPage(int index)
    {
        SerializedProperty page = m_pages.GetArrayElementAtIndex(index);
        SerializedProperty text = page.FindPropertyRelative(TEXT_PROPERTY);
        SerializedProperty duration = page.FindPropertyRelative(DURATION_PROPERTY);

        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.BeginHorizontal();
        DrawSectionTitle($"独り言 {index + 1:00}");

        // ページを上または下に移動する
        bool moveUp;
        bool moveDown;
        using (new EditorGUI.DisabledScope(index == 0))
        {
            moveUp = GUILayout.Button("↑", GUILayout.Width(BUTTON_WIDTH));
        }
        using (new EditorGUI.DisabledScope(index == m_pages.arraySize - 1))
        {
            moveDown = GUILayout.Button("↓", GUILayout.Width(BUTTON_WIDTH));
        }

        bool remove = GUILayout.Button("削除", GUILayout.Width(REMOVE_BUTTON_WIDTH));
        EditorGUILayout.EndHorizontal();
        if (moveUp || moveDown || remove)
        {
            if (remove)
            {
                m_pages.DeleteArrayElementAtIndex(index);
            }
            else
            {
                m_pages.MoveArrayElement(index, moveUp ? index - 1 : index + 1);
            }

            EditorGUILayout.EndVertical();
            return true;
        }

        EditorGUILayout.PropertyField(text, new GUIContent("表示テキスト", "Rich Text対応の独り言です。"));
        EditorGUILayout.PropertyField(duration, new GUIContent("表示時間（秒）", "全文の表示完了から次のページへ進むまでの時間です。"));
        duration.floatValue = Mathf.Max(0.0f, duration.floatValue);
        DrawTextStatus(text.stringValue);
        EditorGUILayout.EndVertical();
        return false;
    }

    /// <summary>
    /// 行別文字数、入力エラー、簡易プレビューを表示します。
    /// </summary>
    private void DrawTextStatus(string text)
    {
        if (MonologueCueTextValidator.TryGetPlainText(text, out string plainText, out _))
        {
            string[] lines = plainText.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            string counts = string.Empty;
            for (int i = 0; i < lines.Length; ++i)
            {
                int count = new StringInfo(lines[i]).LengthInTextElements;
                counts += (i == 0 ? string.Empty : " / ") + $"{i + 1}行目: {count}文字";
            }

            EditorGUILayout.LabelField($"行数: {lines.Length} / {MonologueCueTextValidator.MAX_LINES}", EditorStyles.miniLabel);
            EditorGUILayout.LabelField(counts, EditorStyles.wordWrappedLabel);
        }

        if (!MonologueCueTextValidator.TryValidate(text, out string error))
        {
            EditorGUILayout.HelpBox(error, MessageType.Error);
            return;
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("簡易プレビュー", EditorStyles.miniBoldLabel);
        var previewStyle = new GUIStyle(EditorStyles.label)
        {
            richText = true,
            wordWrap = true,
            alignment = TextAnchor.UpperLeft
        };
        float width = Mathf.Max(1.0f, EditorGUIUtility.currentViewWidth - PREVIEW_WIDTH_PADDING);
        float height = Mathf.Max(MIN_PREVIEW_HEIGHT, previewStyle.CalcHeight(new GUIContent(text), width));
        EditorGUILayout.BeginVertical(EditorStyles.helpBox);
        EditorGUILayout.LabelField(new GUIContent(text), previewStyle, GUILayout.MinHeight(height));
        EditorGUILayout.EndVertical();
        EditorGUILayout.LabelField("※ 実際の改行・太さ・色はゲーム側のTMP設定に依存します。", EditorStyles.wordWrappedLabel);
    }

    /// <summary>
    /// セクション見出しを強調表示します。
    /// </summary>
    private void DrawSectionTitle(string title)
    {
        var style = new GUIStyle(EditorStyles.boldLabel);
        style.normal.textColor = EditorGUIUtility.isProSkin
            ? new Color(0.55f, 0.82f, 1.0f)
            : new Color(0.12f, 0.35f, 0.65f);
        EditorGUILayout.LabelField(title, style);
    }

    /// <summary>
    /// 新しいページを末尾に追加します。
    /// </summary>
    private void AddPage()
    {
        int index = m_pages.arraySize;
        m_pages.InsertArrayElementAtIndex(index);
        SerializedProperty page = m_pages.GetArrayElementAtIndex(index);

        // Unityが前の要素を複製する場合があるため初期値を設定する
        page.FindPropertyRelative(TEXT_PROPERTY).stringValue = string.Empty;
        page.FindPropertyRelative(DURATION_PROPERTY).floatValue = DEFAULT_DISPLAY_DURATION;
    }
}
