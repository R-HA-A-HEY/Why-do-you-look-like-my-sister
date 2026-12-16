using UnityEngine;
using UnityEngine.UIElements;

namespace SisterDemo
{
    internal static class SketchIcons
    {
        public static void Attach(VisualElement root)
        {
            foreach (var name in new[] { "Pen", "Eraser", "Undo", "Clear", "DrawingSettings" })
            {
                var button = root.Q<Button>(name);
                button.style.width = button.style.minWidth = 57 + 20 * button.text.Length;
                button.style.flexShrink = 0;
                button.style.paddingLeft = 37;
                var icon = new VisualElement { pickingMode = PickingMode.Ignore };
                icon.style.position = Position.Absolute;
                icon.style.left = 9;
                icon.style.top = Length.Percent(50);
                icon.style.marginTop = -11;
                icon.style.width = icon.style.height = 22;
                icon.generateVisualContent += ctx => Draw(ctx.painter2D, name, icon.resolvedStyle.color);
                button.Add(icon);
            }
        }

        private static void Draw(Painter2D pen, string name, Color color)
        {
            pen.strokeColor = color;
            pen.lineWidth = 1.9f;
            pen.lineCap = LineCap.Round;
            pen.lineJoin = LineJoin.Round;
            void Stroke(params float[] p)
            {
                pen.BeginPath();
                pen.MoveTo(new Vector2(p[0], p[1]));
                for (int i = 2; i < p.Length; i += 2)
                    pen.LineTo(new Vector2(p[i], p[i + 1]));
                pen.Stroke();
            }
            switch (name)
            {
                case "Pen":
                    Stroke(2,20, 3,15, 16,2, 20,6, 7,19, 2,20);
                    Stroke(13,5, 17,9);
                    break;
                case "Eraser":
                    Stroke(7,19, 2,14, 13,3, 20,10, 11,19, 7,19, 20,19);
                    Stroke(7,9, 14,16);
                    break;
                case "Undo":
                    Stroke(8,3, 2,9, 8,15);
                    pen.BeginPath();
                    pen.MoveTo(new Vector2(2,9));
                    pen.BezierCurveTo(new Vector2(13,8), new Vector2(18,9), new Vector2(20,18));
                    pen.Stroke();
                    break;
                case "Clear":
                    Stroke(3,5, 19,5);
                    Stroke(8,5, 8,2, 14,2, 14,5);
                    Stroke(5,5, 6,20, 16,20, 17,5);
                    Stroke(9,9, 9,16);
                    Stroke(13,9, 13,16);
                    break;
                default:
                    Stroke(2,6, 6,6); Stroke(11,6, 20,6);
                    Stroke(2,16, 11,16); Stroke(16,16, 20,16);
                    Stroke(6,3, 11,3, 11,9, 6,9, 6,3);
                    Stroke(11,13, 16,13, 16,19, 11,19, 11,13);
                    break;
            }
        }
    }
}
