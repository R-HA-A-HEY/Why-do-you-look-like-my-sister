using UnityEngine;
using UnityEngine.UIElements;

namespace SisterDemo
{
    internal static class SisterDemoArt
    {
        internal static void Apply(VisualElement root)
        {
            var texture = Resources.Load<Texture2D>("Demo/Art/SearchLens");
            if (texture == null)
                return;

            var lens = root.Q<VisualElement>("SearchLensArt");
            lens.style.backgroundImage = new StyleBackground(texture);
            lens.RemoveFromClassList("hidden");
            root.Q<VisualElement>("SearchLensFallback").AddToClassList("hidden");
        }
    }
}
