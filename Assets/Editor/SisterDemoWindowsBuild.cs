using System;
using System.IO;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class SisterDemoWindowsBuild
{
    public static void Run()
    {
        var output = Environment.GetEnvironmentVariable("SISTER_DEMO_BUILD_OUTPUT");
        if (string.IsNullOrWhiteSpace(output))
            throw new InvalidOperationException("SISTER_DEMO_BUILD_OUTPUT must specify the player path.");

        output = Path.GetFullPath(output);
        Directory.CreateDirectory(Path.GetDirectoryName(output));
        PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
        PlayerSettings.defaultIsNativeResolution = true;

        SisterUiSmoke.Run();
        var voice = typeof(SisterDemo.SisterDemoController).Assembly.GetType("SisterDemo.DemoVoice", true);
        var paths = (System.Collections.Generic.Dictionary<string, string>)
            voice.GetMethod("RecordingPaths").Invoke(null, null);
        if (paths.Count != 23) throw new InvalidOperationException("Expected 23 voice lines.");
        foreach (var path in paths.Values)
        {
            var clip = Resources.Load<AudioClip>(path);
            if (!clip || clip.length < 0.5f || clip.channels != 1)
                throw new InvalidOperationException("Missing or invalid voice: " + path);
        }
        Debug.Log("VOICE_B_OK 23 recordings");
        foreach (var name in new[] { "Cover", "Tutorial", "Drawing", "Search", "Result" })
            if (!Resources.Load<AudioClip>("Demo/Sound/" + name)) throw new InvalidOperationException(name);
        for (int i = 1; i <= 15; i++)
            if (!Resources.Load<AudioClip>("Demo/Sound/fx" + i.ToString("00"))) throw new InvalidOperationException("fx" + i);
        Debug.Log("SOUND_OK 5 loops and 15 cues");
        VerifyRevealLayers();
        var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = new[] { "Assets/Scenes/DetectiveDemo.unity" },
            locationPathName = output,
            target = BuildTarget.StandaloneWindows64,
            options = BuildOptions.None
        });

        Debug.Log($"Sister demo build: {report.summary.result}, {report.summary.totalErrors} errors, {report.summary.totalWarnings} warnings, {report.summary.totalSize} bytes.");
        if (report.summary.result != BuildResult.Succeeded)
            throw new InvalidOperationException("Sister demo player build failed.");
    }

    private static void VerifyRevealLayers()
    {
        var populate = System.Reflection.Assembly.Load("Assembly-CSharp")
            .GetType("SisterDemo.RevealPortrait", true).GetMethod("Populate");
        string[][] groups =
        {
            new[] { "hair_side", "hair_long", "hair_twin", "hair_bun", "hair_pony", "unknown" },
            new[] { "eye_glasses", "eye_sleepy", "eye_wide", "eye_square", "eye_sun", "unknown" },
            new[] { "mouth_fang", "mouth_o", "mouth_frown", "mouth_pout", "mouth_laugh", "unknown" },
            new[] { "mark_mole", "mark_freckles", "mark_star", "unknown" }
        };
        var portrait = new UnityEngine.UIElements.VisualElement();
        int checkedCases = 0;
        foreach (var hair in groups[0])
        foreach (var eyes in groups[1])
        foreach (var mouth in groups[2])
        foreach (var mark in groups[3])
        {
            string[] traits = { hair, eyes, mouth, mark };
            var rendered = (bool)populate.Invoke(null, new object[] { portrait, traits });
            if (hair == "unknown")
            {
                if (rendered || portrait.childCount != 0)
                    throw new InvalidOperationException("Unknown hair should leave only the player's original portrait visible.");
                checkedCases++;
                continue;
            }
            if (!rendered)
                throw new InvalidOperationException("Could not load reveal portrait art.");

            int layer = 0;
            for (int i = 0; i < traits.Length; i++)
            {
                if (i != 0 && traits[i] == "unknown")
                    continue;
                var wanted = Resources.Load<Texture2D>("Demo/Art/RevealHeads/" + traits[i]);
                if (wanted == null || portrait[layer++].style.backgroundImage.value.texture != wanted)
                    throw new InvalidOperationException("Unexpected portrait texture for " + traits[i]);
            }
            if (portrait.childCount != layer)
                throw new InvalidOperationException("Portrait should contain only traits from the drawing.");
            checkedCases++;
        }
        Debug.Log($"SISTER_REVEAL_LAYERS_OK {checkedCases} combinations, including unknown traits.");
    }
}



