using UnityEditor;
using UnityEngine;

/// <summary>
/// SearchableEnum属性を付けた列挙型フィールドに検索UIを適用します。
/// </summary>
[CustomPropertyDrawer(typeof(SearchableEnumAttribute))]
public sealed class SearchableEnumPropertyDrawer : PropertyDrawer
{
    /// <summary>プロパティに応じた入力欄を描画します。</summary>
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        SearchableEnumField.Draw(position, property, label);
    }

    /// <summary>単一行の高さを返します。</summary>
    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return property != null && property.propertyType == SerializedPropertyType.Enum
            ? EditorGUIUtility.singleLineHeight
            : EditorGUI.GetPropertyHeight(property, label, true);
    }
}
