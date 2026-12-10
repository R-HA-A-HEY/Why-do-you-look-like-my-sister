using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class SystemManager : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    [SerializeField] private Attribute attribute;
    [SerializeField] private CustomRenderTexture CustomRenderTexture;
    [SerializeField] private GameObject canvas;
    [SerializeField] private CustomRenderTextureBrush brush;
    [SerializeField] private CustomRenderTextureBucket bucket;
    private RectTransform rectTransform;
    private InputSystem_Actions inputActions;
    void Awake()
    {
        inputActions = new InputSystem_Actions();
        rectTransform = canvas.GetComponent<RectTransform>();
        canvas.GetComponent<RawImage>().texture = CustomRenderTexture;
        CustomRenderTexture.Initialize();
    }
    void Start()
    {
        inputActions.Game.MouseLeftClick.performed += ctx => OnMouseLeftClick(ctx);
        inputActions.Game.MouseScroll.performed += ctx => OnMouseScroll(ctx);
    }
    void OnEnable()
    {
        inputActions.Enable();
    }
    void OnDisable()
    {
        inputActions.Disable();
    }
    private void OnMouseLeftClick(InputAction.CallbackContext ctx)
    {
        switch (attribute.toolType)
        {
            case Attribute.ToolType.Brush:
                brush.OnMouseLeftClick(ctx, rectTransform, attribute.color, 0.7f);
                break;
            case Attribute.ToolType.Bucket:
                bucket.OnMouseLeftClick(ctx, rectTransform, attribute.color);
                break;
            case Attribute.ToolType.Eraser:
                brush.OnMouseLeftClick(ctx, rectTransform, Color.white, 1f);
                break;
        }
    }
    private void OnMouseScroll(InputAction.CallbackContext ctx)
    {
        switch (attribute.toolType)
        {
            case Attribute.ToolType.Brush:
                brush.OnMouseScroll(ctx);
                break;
            case Attribute.ToolType.Eraser:
                brush.OnMouseScroll(ctx);
                break;
        }
    }
}
