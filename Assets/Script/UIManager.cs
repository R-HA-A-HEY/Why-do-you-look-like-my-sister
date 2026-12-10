using UnityEngine;
using System.IO;
using UnityEngine.UIElements;

public class UIManager : MonoBehaviour
{
    // Start is called once before the first execution of Update after the MonoBehaviour is created
    [SerializeField] private CustomRenderTexture CustomRenderTexture;
    [SerializeField] private UIDocument uiDocument;
    private VisualElement rootVisualElement;
    private Button SaveButton;
    void Start()
    {
        rootVisualElement = uiDocument.rootVisualElement;
        SaveButton = rootVisualElement.Q<Button>("SaveButton");
        SaveButton.clicked += SaveImage;
    }

    // Update is called once per frame
    void Update()
    {
        
    }
    public void SaveImage()
    {
        RenderTexture.active = CustomRenderTexture;
        Texture2D texture = new Texture2D(CustomRenderTexture.width, CustomRenderTexture.height, TextureFormat.RGBA32, false);
        texture.ReadPixels(new Rect(0, 0, CustomRenderTexture.width, CustomRenderTexture.height), 0, 0);
        texture.Apply();

        byte[] bytes = texture.EncodeToPNG();
        Destroy(texture);
        File.WriteAllBytes(Application.dataPath + "/Image.png", bytes);
    }
}
