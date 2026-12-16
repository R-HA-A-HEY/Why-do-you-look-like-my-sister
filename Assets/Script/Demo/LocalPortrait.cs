using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Process = System.Diagnostics.Process;

namespace SisterDemo
{
    internal static class LocalPortrait
    {
        private static Process warm;

        private static Process Run(string args)
        {
            var python = Path.Combine(GameConfig.Folder,
                "ComfyUI", "venv", "Scripts", "python.exe");
            var script = Path.Combine(Application.streamingAssetsPath, "reveal.py");
            try
            {
                var info = new System.Diagnostics.ProcessStartInfo(python, $"\"{script}\" {args}")
                    { CreateNoWindow = true, UseShellExecute = false };
                info.EnvironmentVariables["SISTER_PORT"] = GameConfig.Current.comfyPort.ToString();
                return Process.Start(info);
            }
            catch (Exception e) { Debug.LogWarning(e.Message); return null; }
        }

        public static void Warm()
        {
            if (warm != null && !warm.HasExited) return;
            warm?.Dispose();
            warm = Run("--warm");
        }

        public static IEnumerator Generate(byte[] png, string[] findings, Action<Texture2D> done)
        {
            var id = Path.Combine(Application.temporaryCachePath, Guid.NewGuid().ToString("N"));
            string input = id + ".png", output = id + "-result.png";
            float deadline = Time.realtimeSinceStartup + 95f;
            while (warm != null && !warm.HasExited && Time.realtimeSinceStartup < deadline)
                yield return null;
            try
            {
                File.WriteAllBytes(input, png);
                using var worker = Run($"--game {string.Join(",", findings)} --sketch \"{input}\" --output \"{output}\"");
                if (worker == null) yield break;
                while (!worker.HasExited && Time.realtimeSinceStartup < deadline)
                    yield return null;
                if (!worker.HasExited) { worker.Kill(); yield break; }
                if (worker.ExitCode != 0 || !File.Exists(output))
                {
                    Debug.LogWarning("Local portrait failed. Check RevealComfy/game-server.log.");
                    yield break;
                }
                var image = new Texture2D(2, 2);
                if (image.LoadImage(File.ReadAllBytes(output))) done(image);
                else UnityEngine.Object.Destroy(image);
            }
            finally
            {
                File.Delete(input);
                File.Delete(output);
            }
        }
    }
}
