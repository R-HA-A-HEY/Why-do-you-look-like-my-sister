using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
public class CustomRenderTextureBrush : MonoBehaviour
{
    [SerializeField] private CustomRenderTexture CustomRenderTexture;
    [SerializeField] private float brushSize = 0.1f;
    public void OnMouseLeftClick(InputAction.CallbackContext ctx, RectTransform rectTransform, Color color, float hardness = 0.7f)
    {
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, ctx.ReadValue<Vector2>(), null, out Vector2 localPoint))
        {
            Vector2 _uv = new Vector2((localPoint.x / rectTransform.rect.width) + 0.5f, (localPoint.y / rectTransform.rect.height) + 0.5f);
            Brush(_uv, color, hardness);
        }
    }
    private void Brush(Vector2 uv, Color color, float hardness = 0.7f)
    {
        CustomRenderTexture.material.SetColor("_BrushColor", color);
        CustomRenderTexture.material.SetFloat("_BrushSize", brushSize);
        CustomRenderTexture.material.SetVector("_BrushPos", new Vector4(uv.x, uv.y, 0, 0));
        CustomRenderTexture.material.SetFloat("_BrushHardness", hardness);
        CustomRenderTexture.Update();
    }
    public void OnMouseScroll(InputAction.CallbackContext ctx)
    {
        Vector2 scaleDelta = ctx.ReadValue<Vector2>();
        AdjustBrushSize(scaleDelta.y * 0.005f);
    }
    private void AdjustBrushSize(float value)
    {
        brushSize += value;
        brushSize = Mathf.Clamp(brushSize, 0.001f, 10.0f);
    }
    
}
