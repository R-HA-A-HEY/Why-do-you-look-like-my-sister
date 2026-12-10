using UnityEngine;

[CreateAssetMenu(fileName = "Attribute", menuName = "Scriptable Objects/Attribute")]
public class Attribute : ScriptableObject
{
    public Color color;
    public ToolType toolType;
    public enum ToolType
    {
        Brush,
        Bucket,
        Eraser
    }
}
