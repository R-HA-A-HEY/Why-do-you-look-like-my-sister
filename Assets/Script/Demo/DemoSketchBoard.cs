using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace SisterDemo
{
    internal sealed class DemoSketchBoard : System.IDisposable
    {
        private const int MaxUndo = 12;
        private readonly VisualElement surface;
        private readonly Material brush;
        private readonly List<RenderTexture> undo = new();
        private readonly int strokePass;
        private RenderTexture current;
        private RenderTexture scratch;
        private Vector2 previous;
        private int pointer = -1;

        public System.Action<bool> Motion;
        public System.Action Lift;
        public bool Erasing { get; set; }
        public bool HasUndo => undo.Count > 0;

        public DemoSketchBoard(VisualElement surface, Shader shader)
        {
            this.surface = surface;
            brush = new Material(shader);
            strokePass = brush.FindPass("Continuous Stroke");
            current = NewSurface();
            scratch = NewSurface();
            Clear();

            surface.RegisterCallback<PointerDownEvent>(BeginStroke);
            surface.RegisterCallback<PointerMoveEvent>(ContinueStroke);
            surface.RegisterCallback<PointerUpEvent>(EndStroke);
            surface.RegisterCallback<PointerCaptureOutEvent>(evt => EndContact(evt.pointerId));
            surface.RegisterCallback<PointerCancelEvent>(evt => EndContact(evt.pointerId));
        }

        private static RenderTexture NewSurface()
        {
            var surface = new RenderTexture(768, 576, 0, RenderTextureFormat.ARGB32)
            {
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            surface.Create();
            return surface;
        }

        public void Reset()
        {
            foreach (var texture in undo)
                RenderTexture.ReleaseTemporary(texture);
            undo.Clear();
            Erasing = false;
            Clear();
        }

        public void ClearWithUndo()
        {
            SaveUndo();
            Clear();
        }

        private void Clear()
        {
            RenderTexture previousTarget = RenderTexture.active;
            RenderTexture.active = current;
            GL.Clear(false, true, Color.white);
            RenderTexture.active = previousTarget;
            Display();
        }

        private void Display() => surface.style.backgroundImage = Background.FromRenderTexture(current);

        private void SaveUndo()
        {
            if (undo.Count == MaxUndo)
            {
                RenderTexture.ReleaseTemporary(undo[0]);
                undo.RemoveAt(0);
            }
            RenderTexture saved = RenderTexture.GetTemporary(current.descriptor);
            Graphics.Blit(current, saved);
            undo.Add(saved);
        }

        public void Undo()
        {
            if (!HasUndo)
                return;
            int index = undo.Count - 1;
            Graphics.Blit(undo[index], current);
            RenderTexture.ReleaseTemporary(undo[index]);
            undo.RemoveAt(index);
            Display();
        }

        private Vector2 Uv(Vector2 point) => new(
            Mathf.Clamp01(point.x / surface.contentRect.width),
            1 - Mathf.Clamp01(point.y / surface.contentRect.height));

        private void BeginStroke(PointerDownEvent evt)
        {
            if (pointer != -1 || evt.button != 0)
                return;
            pointer = evt.pointerId;
            surface.CapturePointer(pointer);
            previous = Uv(evt.localPosition);
            SaveUndo();
            Stroke(previous, previous);
            evt.StopPropagation();
        }

        private void ContinueStroke(PointerMoveEvent evt)
        {
            if (evt.pointerId != pointer)
                return;
            Vector2 next = Uv(evt.localPosition);
            if (next != previous) Motion?.Invoke(Erasing);
            Stroke(previous, next);
            previous = next;
        }

        private void EndStroke(PointerUpEvent evt)
        {
            if (evt.pointerId != pointer)
                return;
            Stroke(previous, Uv(evt.localPosition));
            EndContact(evt.pointerId);
            surface.ReleasePointer(evt.pointerId);
        }

        private void EndContact(int id)
        {
            if (id != pointer) return;
            Lift?.Invoke();
            pointer = -1;
        }

        private void Stroke(Vector2 from, Vector2 to)
        {
            brush.SetVector("_BrushStart", new Vector4(from.x, from.y, 0, 0));
            brush.SetVector("_BrushPos", new Vector4(to.x, to.y, 0, 0));
            brush.SetColor("_BrushColor", Erasing ? Color.white : Color.black);
            brush.SetFloat("_BrushSize", Erasing ? .033f : .007f);
            Graphics.Blit(current, scratch, brush, strokePass);
            (current, scratch) = (scratch, current);
            Display();
        }

        // The model reads the cropped black lines on white. The reveal uses the same lines with alpha.
        public byte[] CapturePortrait(out Texture2D ink)
        {
            ink = null;
            var screenshot = new Texture2D(current.width, current.height, TextureFormat.RGB24, false);
            RenderTexture previousTarget = RenderTexture.active;
            RenderTexture.active = current;
            screenshot.ReadPixels(new Rect(0, 0, current.width, current.height), 0, 0);
            RenderTexture.active = previousTarget;
            Color32[] pixels = screenshot.GetPixels32();
            Object.Destroy(screenshot);

            int minX = current.width, minY = current.height, maxX = -1, maxY = -1, marks = 0;
            for (int y = 0; y < current.height; y++)
            for (int x = 0; x < current.width; x++)
            {
                if (pixels[y * current.width + x].r >= 200)
                    continue;
                minX = Mathf.Min(x, minX);
                maxX = Mathf.Max(x, maxX);
                minY = Mathf.Min(y, minY);
                maxY = Mathf.Max(y, maxY);
                marks++;
            }
            if (marks < 40)
                return null;

            int width = maxX - minX + 1;
            int height = maxY - minY + 1;
            int padding = Mathf.Max(18, Mathf.Max(width, height) / 9);
            int size = Mathf.Max(width, height) + 2 * padding;
            int xOffset = (size - width) / 2;
            int yOffset = (size - height) / 2;
            var paper = new Color32[size * size];
            var lines = new Color32[size * size];
            System.Array.Fill(paper, new Color32(255, 255, 255, 255));
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                byte value = pixels[(minY + y) * current.width + minX + x].r;
                int index = (y + yOffset) * size + x + xOffset;
                paper[index] = new Color32(value, value, value, 255);
                lines[index] = new Color32(20, 15, 14, (byte)(255 - value));
            }

            var modelImage = new Texture2D(size, size, TextureFormat.RGB24, false);
            modelImage.SetPixels32(paper);
            modelImage.Apply();
            byte[] png = modelImage.EncodeToPNG();
            Object.Destroy(modelImage);
            ink = new Texture2D(size, size, TextureFormat.RGBA32, false);
            ink.SetPixels32(lines);
            ink.Apply();
            return png;
        }

        public void Dispose()
        {
            foreach (var texture in undo)
                RenderTexture.ReleaseTemporary(texture);
            current.Release();
            scratch.Release();
            Object.Destroy(current);
            Object.Destroy(scratch);
            Object.Destroy(brush);
        }
    }
}
