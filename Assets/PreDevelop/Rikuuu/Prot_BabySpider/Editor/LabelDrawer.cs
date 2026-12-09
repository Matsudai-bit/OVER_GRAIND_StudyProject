using UnityEditor;
using UnityEngine;

/// <summary>
/// LabelAttributeの項目名をInspectorに表示する。
/// </summary>
[CustomPropertyDrawer(typeof(LabelAttribute))]
public class LabelDrawer : PropertyDrawer
{
    public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
    {
        // 属性で指定した項目名に置き換える
        LabelAttribute labelAttribute = (LabelAttribute)attribute;
        label.text = labelAttribute.Label;

        EditorGUI.PropertyField(position, property, label, true);
    }

    public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
    {
        return EditorGUI.GetPropertyHeight(property, label, true);
    }
}