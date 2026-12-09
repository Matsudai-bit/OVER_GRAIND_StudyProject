using UnityEngine;

/// <summary>
/// Inspectorの項目名を指定した文字列に置き換える。
/// </summary>
public class LabelAttribute : PropertyAttribute
{
    // 表示する項目名
    public readonly string Label;

    public LabelAttribute(string label)
    {
        Label = label;
    }
}