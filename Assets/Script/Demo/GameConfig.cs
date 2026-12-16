using System;
using System.IO;
using UnityEngine;

namespace SisterDemo
{
    [Serializable]
    internal sealed class GameConfig
    {
        public bool recognition = false;
        public bool portraits = false;
        public string ollamaUrl = "http://127.0.0.1:11434";
        public int comfyPort = 18291;
        public string textModel = "qwen3.5:4b";
        public string visionModel = "gemma4:12b";
        public static string Folder => Path.Combine(Directory.GetParent(Application.dataPath).FullName, "AI");
        public static GameConfig Current { get; private set; } = new GameConfig();

        public static void Load()
        {
            Current = new GameConfig();
            string file = Path.Combine(Folder, "config.json");
            if (!File.Exists(file)) return;
            try
            {
                var config = new GameConfig();
                JsonUtility.FromJsonOverwrite(File.ReadAllText(file), config);
                var endpoint = new Uri(config.ollamaUrl);
                if (!endpoint.IsLoopback || endpoint.Scheme != "http" ||
                    config.comfyPort < 1024 || config.comfyPort > 65535 ||
                    string.IsNullOrWhiteSpace(config.visionModel) || string.IsNullOrWhiteSpace(config.textModel))
                    throw new FormatException("Invalid local AI settings");
                config.portraits &= config.recognition;
                Current = config;
            }
            catch (Exception e) { Debug.LogWarning("Offline demo: " + e.Message); }
        }
    }
}
