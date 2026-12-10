using System.Collections.Generic;
using Unity.AppUI.UI;
using UnityEngine;
using UnityEngine.InputSystem;

public class CustomRenderTextureBucket : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    [SerializeField] private CustomRenderTexture CustomRenderTexture;
    [SerializeField] private int colorTolerance = 10;
    private Texture2D texture;
    public void OnMouseLeftClick(InputAction.CallbackContext ctx, RectTransform rectTransform, Color color)
    {
        if(RectTransformUtility.ScreenPointToLocalPointInRectangle(rectTransform, ctx.ReadValue<Vector2>(), null, out Vector2 localPoint))
        {
            Vector2 _uv = new Vector2((localPoint.x / rectTransform.rect.width) + 0.5f, (localPoint.y / rectTransform.rect.height) + 0.5f);
            Bucket(_uv, color);
        }
    }
    private void Bucket(Vector2 uv, Color color)
    {
        int width = CustomRenderTexture.width;
        int height = CustomRenderTexture.height;

        int pointX = Mathf.Clamp(Mathf.FloorToInt(uv.x * width), 0, width - 1);
        int pointY = Mathf.Clamp(Mathf.FloorToInt(uv.y * height), 0, height - 1);

        RenderTexture prevActive = RenderTexture.active;
        RenderTexture.active = CustomRenderTexture;
        texture = new Texture2D(width, height, TextureFormat.RGBA32, false, !CustomRenderTexture.sRGB);
        texture.ReadPixels(new Rect(0, 0, width, height), 0, 0);
        texture.Apply();
        RenderTexture.active = prevActive;

        Color32[] pixels = texture.GetPixels32();
        int start = pointY * width + pointX;
        Color32 targetColor = pixels[start];
        Color fill = color;
        if (QualitySettings.activeColorSpace == ColorSpace.Linear && !CustomRenderTexture.sRGB)
        {
            fill = color.linear;
        }
        Color32 fillColor = fill;

        if(IsColorSimilar(targetColor, fillColor, colorTolerance))
        {
            return;
        }

        bool[] visited = new bool[pixels.Length];
        Queue<int> queue = new Queue<int>();

        queue.Enqueue(start);
        visited[start] = true;
        while(queue.Count > 0)
        {
            int index = queue.Dequeue();
            pixels[index] = fillColor;

            int x = index % width;
            int y = index / width;

            TryEnqueue(x + 1, y, width, height, pixels, targetColor, visited, queue);
            TryEnqueue(x - 1, y, width, height, pixels, targetColor, visited, queue);
            TryEnqueue(x, y + 1, width, height, pixels, targetColor, visited, queue);
            TryEnqueue(x, y - 1, width, height, pixels, targetColor, visited, queue);
        }
        texture.SetPixels32(pixels);
        texture.Apply();

        CustomRenderTexture.initializationSource = CustomRenderTextureInitializationSource.TextureAndColor;
        CustomRenderTexture.initializationTexture = texture;
        CustomRenderTexture.initializationColor = Color.white;
        CustomRenderTexture.Initialize();
    }
    private void TryEnqueue(int x, int y, int width, int height, Color32[] pixels, Color32 targetColor, bool[] visited, Queue<int> queue)
    {
        if(x >= width || x < 0 || y >= height || y < 0) return;
        int index = y * width + x;
        if(visited[index]) return;
        if(IsColorSimilar(pixels[index], targetColor, colorTolerance))
        {
            queue.Enqueue(index);
        }
        visited[index] = true;
    }
    private bool IsColorSimilar(Color32 a, Color32 b, int tolerance)
    {
        return Mathf.Abs(a.r - b.r) <= tolerance &&
               Mathf.Abs(a.g - b.g) <= tolerance &&
               Mathf.Abs(a.b - b.b) <= tolerance;
    }
    void OnDestroy()
    {
        CustomRenderTexture.Release();
        Destroy(texture);
    }
}
