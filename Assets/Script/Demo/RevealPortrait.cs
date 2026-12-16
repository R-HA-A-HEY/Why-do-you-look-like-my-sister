using UnityEngine;
using UnityEngine.UIElements;

namespace SisterDemo
{
    internal static class RevealPortrait
    {
        private const string ArtPath = "Demo/Art/RevealHeads/";

        public static bool Populate(VisualElement portrait, string[] findings)
        {
            portrait.Clear();
            // An unrecognized hairstyle keeps the player's actual outline in the reveal.
            if (findings[0] == "unknown")
                return false;

            var head = Resources.Load<Texture2D>(ArtPath + findings[0]);
            if (head == null)
                return false;

            Add(portrait, head);
            for (int group = 1; group < findings.Length; group++)
            {
                var feature = Resources.Load<Texture2D>(ArtPath + findings[group]);
                if (feature != null && findings[group] != "unknown")
                    Add(portrait, feature);
            }
            return true;
        }

        private static void Add(VisualElement portrait, Texture2D texture)
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.AddToClassList("target-layer");
            layer.style.backgroundImage = new StyleBackground(texture);
            portrait.Add(layer);
        }
    }
}
