using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.IMGUI.Controls;
using UnityEngine;

/// <summary>
/// SerializedPropertyのenum値を名前検索できるポップアップで選択します。
/// UnityEditor専用の共通UIです。AudioID以外の列挙型にも使用できます。
/// </summary>
public static class SearchableEnumField
{
    private const float POPUP_WIDTH = 400.0f;
    private const float POPUP_HEIGHT = 380.0f;
    private const float POPUP_HORIZONTAL_MARGIN = 10.0f;
    private const float ITEM_HEIGHT = 23.0f;
    private const int MAX_VISIBLE_RESULTS = 150;
    private const int NO_SELECTION = -1;

    /// <summary>
    /// EditorGUILayoutで検索可能な列挙型フィールドを描画します。
    /// </summary>
    /// <param name="property">SerializedPropertyType.Enumのプロパティ。</param>
    /// <param name="label">フィールドのラベル。省略時はプロパティ名を使用します。</param>
    public static void DrawLayout(SerializedProperty property, GUIContent label = null)
    {
        if (property == null)
        {
            return;
        }

        Rect rect = EditorGUILayout.GetControlRect(false, EditorGUIUtility.singleLineHeight);
        Draw(rect, property, label ?? new GUIContent(property.displayName));
    }

    /// <summary>
    /// 指定位置に検索可能な列挙型フィールドを描画します。
    /// </summary>
    /// <param name="position">描画位置。</param>
    /// <param name="property">SerializedPropertyType.Enumのプロパティ。</param>
    /// <param name="label">フィールドラベル。</param>
    public static void Draw(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property == null)
        {
            return;
        }

        GUIContent content = label ?? GUIContent.none;
        if (property.propertyType != SerializedPropertyType.Enum)
        {
            EditorGUI.PropertyField(position, property, content, true);
            return;
        }

        EditorGUI.BeginProperty(position, content, property);
        Rect fieldRect = EditorGUI.PrefixLabel(position, content);

        string[] enumNames = property.enumNames;
        string[] displayNames = property.enumDisplayNames;
        int currentIndex = property.enumValueIndex;

        string currentName = property.hasMultipleDifferentValues
            ? "-- 複数の値 --"
            : currentIndex >= 0 && currentIndex < enumNames.Length
                ? enumNames[currentIndex]
                : "<未定義の値>";

        GUIContent buttonContent = new GUIContent(currentName, "クリックして列挙値を名前で検索します。");
        if (GUI.Button(fieldRect, buttonContent, EditorStyles.popup))
        {
            PopupWindow.Show(fieldRect, new SearchableEnumPopup(
                property.serializedObject.targetObjects,
                property.propertyPath,
                enumNames,
                displayNames,
                currentIndex));
        }

        EditorGUI.EndProperty();
    }

    /// <summary>
    /// 検索・候補表示・選択確定を担当する独立したポップアップです。
    /// </summary>
    private sealed class SearchableEnumPopup : PopupWindowContent
    {
        // 選択対象の再検索に必要な情報を保持します。
        private readonly UnityEngine.Object[] m_targets;
        private readonly string m_propertyPath;
        private readonly string[] m_enumNames;
        private readonly string[] m_displayNames;
        private readonly SearchField m_searchField = new SearchField();
        private readonly List<int> m_filteredIndices = new List<int>();

        private string m_searchText = string.Empty;
        private Vector2 m_scrollPosition;
        private int m_selectedIndex;
        private bool m_shouldFocusSearch = true;

        /// <summary>検索対象のプロパティ情報を保存します。</summary>
        public SearchableEnumPopup(UnityEngine.Object[] targets, string propertyPath,
            string[] enumNames, string[] displayNames, int currentIndex)
        {
            m_targets = targets;
            m_propertyPath = propertyPath;
            m_enumNames = enumNames ?? Array.Empty<string>();
            m_displayNames = displayNames ?? Array.Empty<string>();
            m_selectedIndex = currentIndex;
            RefreshMatches();
        }

        /// <summary>ポップアップの大きさを返します。</summary>
        public override Vector2 GetWindowSize()
        {
            return new Vector2(POPUP_WIDTH, POPUP_HEIGHT);
        }

        /// <summary>検索欄と候補を描画します。</summary>
        public override void OnGUI(Rect rect)
        {
            // 左右に余白を設け、候補名がウィンドウの端に接しないようにします。
            Rect contentRect = new Rect(
                rect.x + POPUP_HORIZONTAL_MARGIN,
                rect.y,
                Mathf.Max(0.0f, rect.width - POPUP_HORIZONTAL_MARGIN * 2.0f),
                rect.height);
            GUILayout.BeginArea(contentRect);

            EditorGUILayout.Space(5.0f);
            EditorGUILayout.LabelField("列挙型の名前を検索", EditorStyles.boldLabel);

            // SearchFieldにキー入力が処理される前に候補操作を受け取ります。
            HandleKeyboard();

            EditorGUI.BeginChangeCheck();
            m_searchText = m_searchField.OnGUI(m_searchText);
            if (EditorGUI.EndChangeCheck())
            {
                m_scrollPosition = Vector2.zero;
                RefreshMatches();
            }

            if (m_shouldFocusSearch && Event.current.type == EventType.Repaint)
            {
                m_searchField.SetFocus();
                m_shouldFocusSearch = false;
            }

            EditorGUILayout.LabelField(
                $"検索結果：{m_filteredIndices.Count} / {m_enumNames.Length} 件",
                EditorStyles.miniLabel);

            m_scrollPosition = EditorGUILayout.BeginScrollView(m_scrollPosition);

            if (m_filteredIndices.Count == 0)
            {
                EditorGUILayout.HelpBox("一致する列挙値がありません。", MessageType.Info);
            }
            else
            {
                int visibleCount = Mathf.Min(m_filteredIndices.Count, MAX_VISIBLE_RESULTS);
                for (int i = 0; i < visibleCount; i++)
                {
                    int enumIndex = m_filteredIndices[i];
                    DrawOption(enumIndex);
                }

                if (m_filteredIndices.Count > MAX_VISIBLE_RESULTS)
                {
                    EditorGUILayout.HelpBox(
                        $"先頭{MAX_VISIBLE_RESULTS}件のみ表示しています。検索条件を追加してください。",
                        MessageType.None);
                }
            }

            EditorGUILayout.EndScrollView();
            EditorGUILayout.Space(3.0f);
            EditorGUILayout.LabelField("↑↓：選択  Enter：確定  Esc：閉じる", EditorStyles.miniLabel);

            GUILayout.EndArea();
        }

        /// <summary>現在の検索文字列から候補を更新します。</summary>
        private void RefreshMatches()
        {
            m_filteredIndices.Clear();
            string query = m_searchText.Trim();
            string[] terms = query.Split(new[] { ' ', '　' }, StringSplitOptions.RemoveEmptyEntries);

            for (int i = 0; i < m_enumNames.Length; i++)
            {
                string name = m_enumNames[i];
                string displayName = i < m_displayNames.Length ? m_displayNames[i] : string.Empty;
                bool matches = true;

                foreach (string term in terms)
                {
                    if (name.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0 &&
                        displayName.IndexOf(term, StringComparison.OrdinalIgnoreCase) < 0)
                    {
                        matches = false;
                        break;
                    }
                }

                if (matches)
                {
                    m_filteredIndices.Add(i);
                }
            }

            // 現在選択中の項目が絞り込みで消えた場合は、先頭を選択します。
            if (!m_filteredIndices.Contains(m_selectedIndex))
            {
                m_selectedIndex = m_filteredIndices.Count > 0
                    ? m_filteredIndices[0]
                    : NO_SELECTION;
            }
        }

        /// <summary>候補1件を描画します。</summary>
        private void DrawOption(int enumIndex)
        {
            Rect itemRect = GUILayoutUtility.GetRect(0.0f, ITEM_HEIGHT, GUILayout.ExpandWidth(true));
            bool isSelected = enumIndex == m_selectedIndex;

            if (Event.current.type == EventType.Repaint && isSelected)
            {
                Color highlight = EditorGUIUtility.isProSkin
                    ? new Color(0.22f, 0.39f, 0.55f, 0.75f)
                    : new Color(0.53f, 0.71f, 0.90f, 0.70f);
                EditorGUI.DrawRect(itemRect, highlight);
            }

            string name = m_enumNames[enumIndex];
            GUIContent option = new GUIContent(name, "選択すると元のInspectorに反映されます。");
            if (GUI.Button(itemRect, option, EditorStyles.label))
            {
                ApplySelection(enumIndex);
            }
        }

        /// <summary>カーソル移動・確定・キャンセルを処理します。</summary>
        private void HandleKeyboard()
        {
            Event currentEvent = Event.current;
            if (currentEvent.type != EventType.KeyDown)
            {
                return;
            }

            if (currentEvent.keyCode == KeyCode.Escape)
            {
                currentEvent.Use();
                editorWindow.Close();
                return;
            }

            if (currentEvent.keyCode == KeyCode.Return || currentEvent.keyCode == KeyCode.KeypadEnter)
            {
                if (m_selectedIndex != NO_SELECTION)
                {
                    currentEvent.Use();
                    ApplySelection(m_selectedIndex);
                }

                return;
            }

            // 候補が非常に多い場合は表示中の件数だけをキーボード操作の対象とします。
            int selectableCount = Mathf.Min(m_filteredIndices.Count, MAX_VISIBLE_RESULTS);
            int selectionPosition = m_filteredIndices.IndexOf(m_selectedIndex);
            if (currentEvent.keyCode == KeyCode.DownArrow)
            {
                if (selectableCount > 0)
                {
                    selectionPosition = Mathf.Min(selectionPosition + 1, selectableCount - 1);
                    m_selectedIndex = m_filteredIndices[selectionPosition];
                    m_scrollPosition.y = Mathf.Max(0.0f,
                        selectionPosition * ITEM_HEIGHT - POPUP_HEIGHT * 0.5f);
                }

                currentEvent.Use();
            }
            else if (currentEvent.keyCode == KeyCode.UpArrow)
            {
                if (selectableCount > 0)
                {
                    selectionPosition = Mathf.Max(selectionPosition - 1, 0);
                    m_selectedIndex = m_filteredIndices[selectionPosition];
                    m_scrollPosition.y = Mathf.Max(0.0f,
                        selectionPosition * ITEM_HEIGHT - POPUP_HEIGHT * 0.5f);
                }

                currentEvent.Use();
            }
        }

        /// <summary>選択値を各対象オブジェクトへUndo対応で保存します。</summary>
        private void ApplySelection(int enumIndex)
        {
            if (m_targets == null || enumIndex < 0 || enumIndex >= m_enumNames.Length)
            {
                return;
            }

            foreach (UnityEngine.Object target in m_targets)
            {
                if (target == null)
                {
                    continue;
                }

                // ポップアップ表示中に対象が編集されても古いSerializedPropertyを使いません。
                SerializedObject serializedObject = new SerializedObject(target);
                SerializedProperty property = serializedObject.FindProperty(m_propertyPath);
                if (property == null || property.propertyType != SerializedPropertyType.Enum)
                {
                    continue;
                }

                property.enumValueIndex = enumIndex;
                serializedObject.ApplyModifiedProperties();
            }

            editorWindow.Close();
        }
    }
}
