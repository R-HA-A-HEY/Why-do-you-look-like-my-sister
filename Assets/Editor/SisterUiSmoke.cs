using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UIElements;

public static class SisterUiSmoke
{
    public static void Run()
    {
        EditorSceneManager.OpenScene("Assets/Scenes/DetectiveDemo.unity");
        var document = UnityEngine.Object.FindFirstObjectByType<UIDocument>();
        Require(document != null && document.visualTreeAsset != null && document.panelSettings != null, "Scene has a wired UI Document.");
        var visualTree = document.visualTreeAsset;
        Require(visualTree != null, "Scene UI asset loads.");
        var root = visualTree.CloneTree();
        string[] names =
        {
            "Frame", "Cover", "CoverArt", "Accept", "OpenSettings", "Tutorial", "TutorialLine",
            "Drawing", "Messages", "CallProgress", "DrawingSettings", "RetryClues", "Sketch", "Pen", "Eraser", "Undo",
            "Clear", "DrawingFeedback", "Submit", "Search", "SearchTitle", "SearchStatus", "SearchInk", "Lens", "SearchLensArt",
            "SearchLensFallback", "SearchBack", "Result", "CandidateFace", "CandidateBody", "CandidateInk", "CandidateRender",
            "TargetCard", "TargetArt", "RevealLens", "DetectiveHands", "Verdict", "Outcome", "Reaction", "Score", "MatchDetails", "PlayAgain", "GoHome",
            "Settings", "VoiceVolume", "MusicVolume", "EffectsVolume", "ShowText", "ClueModel", "VisionModel", "CloseSettings"
        };
        foreach (string name in names)
            Require(root.Query<VisualElement>(name).ToList().Count == 1, "Exactly one UI element named " + name);

        var frame = root.Q<VisualElement>("Frame");
        Require(frame.childCount == 6, "Six components are instantiated.");
        for (int i = 0; i < frame.childCount; i++)
            Require(frame[i].pickingMode == PickingMode.Ignore, "Component wrappers do not intercept interaction.");

        string[] art = { "115-1_HAII_text", "PrintBackdrop", "Caller", "RevealRoom", "CandidateBody", "DetectiveHands", "SearchLens" };
        foreach (string name in art)
            Require(Resources.Load<Texture2D>("Demo/Art/" + name) != null, "Texture is loadable: " + name);
        var artLoader = typeof(SisterDemo.SisterDemoController).Assembly.GetType("SisterDemo.SisterDemoArt");
        var apply = artLoader.GetMethod("Apply", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.NonPublic);
        apply.Invoke(null, new object[] { root });
        Require(!root.Q("SearchLensArt").ClassListContains("hidden") && root.Q("SearchLensFallback").ClassListContains("hidden"), "Imported chrome lens replaces fallback.");

        string[] layers = { "CandidateInk", "CandidateRender" };
        Require(layers.All(name => root.Q(name).parent.name == "CandidateFace"), "Hand-drawn and rendered faces share an anchor.");
        Require(root.Q("CandidateFace").parent == root.Q("CandidateBody").parent, "The clothing sits below the independent face layers.");
        Debug.Log("SISTER_UI_SMOKE_OK " + names.Length + " bindings | " + art.Length + " textures | six components and scene wiring");
    }

    static void Require(bool passed, string description)
    {
        if (!passed)
            throw new InvalidOperationException(description);
    }
}












