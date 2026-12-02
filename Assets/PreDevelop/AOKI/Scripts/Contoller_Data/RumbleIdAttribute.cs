using System.Collections.Generic;
using UnityEngine;

#if UNITY_EDITOR
using UnityEditor;
#endif

/// <summary>
/// stringフィールドをRumbleDatabaseのID選択プルダウンにする属性。
/// </summary>
public class RumbleIdAttribute : PropertyAttribute { }

#if UNITY_EDITOR
[CustomPropertyDrawer(typeof(RumbleIdAttribute))]
public class RumbleIdDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        if (property.propertyType != SerializedPropertyType.String)
        {
            EditorGUI.PropertyField(position, property, label);
            return;
        }

        List<string> idList = CollectAllIds();
        // 先頭に NONE（未設定）を追加
        List<string> displayOptions = new List<string>(idList.Count + 2) { "NONE" };
        displayOptions.AddRange(idList);

        string current = property.stringValue;
        int selectedIndex = 0;

        if (!string.IsNullOrEmpty(current) && current != "NONE")
        {
            int found = idList.IndexOf(current);
            if (found >= 0)
            {
                selectedIndex = found + 1; // "NONE" の分 +1
            }
            else
            {
                // データベースから削除されたIDが入っていた場合も消えないよう表示
                displayOptions.Add($"{current} (Missing)");
                selectedIndex = displayOptions.Count - 1;
            }
        }

        EditorGUI.BeginProperty(position, label, property);
        int newIndex = EditorGUI.Popup(position, label.text, selectedIndex, displayOptions.ToArray());

        if (newIndex != selectedIndex)
        {
            property.stringValue = (newIndex == 0) ? string.Empty : displayOptions[newIndex].Replace(" (Missing)", "");
        }
        EditorGUI.EndProperty();
    }

    private static List<string> CollectAllIds()
    {
        List<string> ids = new List<string>();
        HashSet<string> seen = new HashSet<string>();

        // 1. シーン上の RumbleManager に割り当てられている Database を優先検索
        RumbleManager manager = Object.FindFirstObjectByType<RumbleManager>();
        if (manager != null)
        {
            SerializedObject so = new SerializedObject(manager);
            SerializedProperty dbProp = so.FindProperty("m_database");
            if (dbProp != null && dbProp.objectReferenceValue is RumbleDatabase activeDb)
            {
                AddIdsFromDatabase(activeDb, ids, seen);
                if (ids.Count > 0) return ids;
            }
        }

        // 2. 見つからない場合はプロジェクト内の全 RumbleDatabase アセットから取得
        string[] guids = AssetDatabase.FindAssets("t:RumbleDatabase");
        for (int i = 0; i < guids.Length; i++)
        {
            string path = AssetDatabase.GUIDToAssetPath(guids[i]);
            RumbleDatabase db = AssetDatabase.LoadAssetAtPath<RumbleDatabase>(path);
            if (db != null)
            {
                AddIdsFromDatabase(db, ids, seen);
            }
        }

        return ids;
    }

    private static void AddIdsFromDatabase(RumbleDatabase db, List<string> ids, HashSet<string> seen)
    {
        if (db.Entries == null) return;

        for (int i = 0; i < db.Entries.Count; i++)
        {
            var entry = db.Entries[i];
            if (entry == null || string.IsNullOrEmpty(entry.m_id)) continue;
            if (seen.Add(entry.m_id))
            {
                ids.Add(entry.m_id);
            }
        }
    }
}
#endif