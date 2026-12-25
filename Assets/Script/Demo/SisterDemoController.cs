using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.UIElements;

namespace SisterDemo
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class SisterDemoController : MonoBehaviour
    {
        [SerializeField] private Shader painterShader;

        private const string ScriptedCall = "照講稿播放";

        private VisualElement root;
        private VisualElement screen;
        private ScrollView messages;
        private DemoSketchBoard board;
        private DemoVoice voice;
        private GameSound sound;
        private Coroutine incoming;
        private Font bodyFont;
        private Font titleFont;
        private CaseCatalog catalog;
        private CaseCatalog.Feature[] target;
        private string[] clues;
        private Texture2D playerInk;
        private byte[] submittedImage;
        private int tutorialIndex;
        private int revealedClues;
        private bool showText;
        private bool speechFailed;
        private bool searching;
        private string clueError;
        private string clueModel;
        private string visionModel;

        private void Start()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            // A previously saved windowed resolution can override the build defaults.
            var display = Screen.mainWindowDisplayInfo;
            Screen.SetResolution(display.width, display.height, FullScreenMode.FullScreenWindow);
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
#endif
            root = GetComponent<UIDocument>().rootVisualElement;
            SisterDemoArt.Apply(root);
            SketchIcons.Attach(root);
            GameConfig.Load();
            if (GameConfig.Current.portraits) LocalPortrait.Warm();
            catalog = JsonUtility.FromJson<CaseCatalog>(Resources.Load<TextAsset>("Demo/Cases").text);
            messages = Ui<ScrollView>("Messages");
            board = new DemoSketchBoard(Ui<VisualElement>("Sketch"), painterShader);
            voice = gameObject.AddComponent<DemoVoice>();
            sound = gameObject.AddComponent<GameSound>();
            board.Motion = sound.Stroke;
            board.Lift = sound.StopStroke;
            bodyFont = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft JhengHei", "Noto Sans TC", "Arial" }, 32);
            titleFont = Font.CreateDynamicFontFromOSFont(new[] { "MingLiU", "Noto Serif TC", "Microsoft JhengHei" }, 32);
            root.Query<TextElement>().ForEach(StyleFont);
            if (bodyFont != null)
                root.style.unityFontDefinition = FontDefinition.FromFont(bodyFont);

            Bind("Accept", Accept);
            Ui<VisualElement>("Tutorial").RegisterCallback<ClickEvent>(evt =>
            {
                if (evt.button == 0 && screen?.name == "Tutorial")
                    NextTutorialLine();
            });
            Bind("RetryClues", () => StartCoroutine(GenerateClues()));
            Bind("Pen", () => SetEraser(false));
            Bind("Eraser", () => SetEraser(true));
            Bind("Undo", board.Undo);
            Bind("Clear", board.ClearWithUndo);
            Bind("Submit", Submit);
            Bind("SearchBack", BackToBoard);
            Bind("PlayAgain", PlayAgain);
            Bind("GoHome", () => Show("Cover"));
            Bind("OpenSettings", OpenSettings);
            Bind("DrawingSettings", OpenSettings);
            Bind("CloseSettings", () => Visible("Settings", false));
            ConfigureSettings();
            Show("Cover");
        }

        private T Ui<T>(string name) where T : VisualElement => root.Q<T>(name);
        private void Bind(string name, Action action) => Ui<Button>(name).clicked += () => { sound.Button(name); action(); };
        private void Text(string name, string value) => Ui<Label>(name).text = value;
        private void Visible(string name, bool shown) => Ui<VisualElement>(name).EnableInClassList("hidden", !shown);
        private void Enabled(string name, bool enabled) => Ui<Button>(name).SetEnabled(enabled);

        private void StyleFont(TextElement element)
        {
            Font font = element.ClassListContains("serif") ? titleFont : bodyFont;
            if (font != null)
                element.style.unityFontDefinition = FontDefinition.FromFont(font);
        }

        private void Show(string name)
        {
            voice.StopSpeech();
            sound.Scene(name);
            screen?.AddToClassList("hidden");
            screen = Ui<VisualElement>(name);
            screen.RemoveFromClassList("hidden");
            Visible("Settings", false);
        }

        private void OpenSettings() => Visible("Settings", true);

        private void ConfigureSettings()
        {
            var voiceVolume = Ui<Slider>("VoiceVolume");
            voiceVolume.value = PlayerPrefs.GetFloat("SisterDemo.Voice", .85f);
            voice.SetVolume(voiceVolume.value);
            voiceVolume.RegisterValueChangedCallback(evt =>
            {
                voice.SetVolume(evt.newValue);
                PlayerPrefs.SetFloat("SisterDemo.Voice", evt.newValue);
            });

            var musicVolume = Ui<Slider>("MusicVolume");
            sound.MusicVolume = musicVolume.value = PlayerPrefs.GetFloat("SisterDemo.Music", .35f);
            musicVolume.RegisterValueChangedCallback(evt =>
            {
                sound.MusicVolume = evt.newValue;
                PlayerPrefs.SetFloat("SisterDemo.Music", evt.newValue);
            });
            var effectsVolume = Ui<Slider>("EffectsVolume");
            sound.EffectsVolume = effectsVolume.value = PlayerPrefs.GetFloat("SisterDemo.Effects", .45f);
            effectsVolume.RegisterValueChangedCallback(evt =>
            {
                sound.EffectsVolume = evt.newValue;
                PlayerPrefs.SetFloat("SisterDemo.Effects", evt.newValue);
            });

            var subtitles = Ui<Toggle>("ShowText");
            showText = subtitles.value = PlayerPrefs.GetInt("SisterDemo.Subtitles", 1) == 1;
            subtitles.RegisterValueChangedCallback(evt =>
            {
                showText = evt.newValue;
                PlayerPrefs.SetInt("SisterDemo.Subtitles", showText ? 1 : 0);
                if (screen?.name == "Drawing")
                    RefreshCall();
            });

            if (!GameConfig.Current.recognition)
            {
                clueModel = ScriptedCall;
                Ui<DropdownField>("ClueModel").SetEnabled(false);
                Ui<DropdownField>("VisionModel").SetEnabled(false);
                Ui<Label>("ModeNote").text = "離線展示｜使用固定講稿，無 AI 評分或生圖。";
                return;
            }
            ConfigureModel("ClueModel", ScriptedCall, value => clueModel = value);
            ConfigureModel("VisionModel", GameConfig.Current.visionModel, value => visionModel = value);
        }

        private void ConfigureModel(string field, string recommended, Action<string> setModel)
        {
            var models = Ui<DropdownField>(field);
            var choices = new List<string> { GameConfig.Current.textModel, GameConfig.Current.visionModel };
            if (field == "ClueModel")
                choices.Insert(0, ScriptedCall);
            models.choices = choices;
            string key = field == "ClueModel" ? "SisterDemo.CallMode" : "SisterDemo." + field;
            string saved = PlayerPrefs.GetString(key, recommended);
            models.value = models.choices.Contains(saved) ? saved : recommended;
            setModel(models.value);
            models.RegisterValueChangedCallback(evt =>
            {
                setModel(evt.newValue);
                PlayerPrefs.SetString(key, evt.newValue);
            });
        }

        private void Accept()
        {
            NewCase();
            Show("Tutorial");
            tutorialIndex = 0;
            Text("TutorialLine", "委託人來電中…");
            incoming = StartCoroutine(Ring());
        }

        private IEnumerator Ring()
        {
            yield return new WaitForSecondsRealtime(.3f);
            sound.Phone(4);
            yield return new WaitForSecondsRealtime(1.18f);
            sound.Phone(5);
            yield return new WaitForSecondsRealtime(.36f);
            incoming = null;
            PlayTutorialLine();
        }

        private void NewCase()
        {
            target = catalog.Draw(target);
            clues = null;
            clueError = null;
            revealedClues = 0;
            submittedImage = null;
            if (playerInk != null)
                Destroy(playerInk);
            playerInk = null;
            board.Reset();
            SetEraser(false);
            Text("DrawingFeedback", "");
            StartCoroutine(GenerateClues());
        }

        private void PlayTutorialLine()
        {
            string line = catalog.opening[tutorialIndex];
            Text("TutorialLine", line);
            voice.Speak(line, finished: NextTutorialLine);
        }

        private void NextTutorialLine()
        {
            if (incoming != null)
            {
                StopCoroutine(incoming);
                incoming = null;
                sound.EndCallIntro();
                PlayTutorialLine();
                return;
            }
            if (tutorialIndex + 1 == catalog.opening.Length)
            {
                EnterCall();
                return;
            }
            tutorialIndex++;
            PlayTutorialLine();
        }

        private IEnumerator GenerateClues()
        {
            if (clueModel == ScriptedCall)
            {
                clues = target.Select(feature => feature.line).ToArray();
                clueError = null;
                if (screen?.name == "Drawing")
                    StartCallIfReady();
                yield break;
            }
            clueError = null;
            if (screen?.name == "Drawing")
                RefreshCall();

            yield return LocalCaseAi.WriteClues(clueModel, target, (lines, error) =>
            {
                clues = lines;
                clueError = error;
            });
            if (screen?.name == "Drawing")
                StartCallIfReady();
        }

        private void PlayAgain()
        {
            NewCase();
            EnterCall();
        }

        private void EnterCall()
        {
            Show("Drawing");
            StartCallIfReady();
        }

        private void StartCallIfReady()
        {
            if (clues != null && revealedClues == 0)
                NextClue();
            else
                RefreshCall();
        }

        private void NextClue()
        {
            if (revealedClues >= clues.Length)
            {
                sound.Cue(6);
                return;
            }
            string line = clues[revealedClues++];
            RefreshCall();
            voice.Speak(line, () =>
            {
                speechFailed = true;
                RefreshCall();
            }, finished: NextClue);
        }

        private void RefreshCall()
        {
            messages.Clear();
            Text("CallProgress", $"{revealedClues} / {catalog.groups.Length}");
            if (clues == null)
            {
                string status = clueError ?? "委託人正在整理口述線索…";
                var note = new Label(status);
                note.AddToClassList("call-note");
                StyleFont(note);
                messages.Add(note);
            }
            else
            {
                for (int i = 0; i < revealedClues; i++)
                {
                    var bubble = new Label(showText || speechFailed ? clues[i] : $"語音線索 {i + 1}");
                    bubble.AddToClassList("message-bubble");
                    StyleFont(bubble);
                    messages.Add(bubble);
                    if (i == revealedClues - 1)
                        bubble.schedule.Execute(() => messages.ScrollTo(bubble));
                }
            }

            Visible("RetryClues", clueError != null);
            Enabled("Submit", clues != null && revealedClues == clues.Length);
        }

        private void SetEraser(bool eraser)
        {
            board.Erasing = eraser;
            Ui<Button>("Pen").EnableInClassList("selected", !eraser);
            Ui<Button>("Eraser").EnableInClassList("selected", eraser);
        }

        private void Submit()
        {
            if (searching || clues == null || revealedClues < clues.Length)
                return;
            submittedImage = board.CapturePortrait(out Texture2D ink);
            if (submittedImage == null)
            {
                Text("DrawingFeedback", "尋人啟事還是空的。先畫一張畫像吧。");
                return;
            }
            if (playerInk != null)
                Destroy(playerInk);
            playerInk = ink;
            StartCoroutine(FindSister());
        }

        private IEnumerator FindSister()
        {
            searching = true;
            Show("Search");
            Ui<VisualElement>("SearchInk").style.backgroundImage = new StyleBackground(playerInk);
            Text("SearchTitle", "正在尋找妹妹");
            Text("SearchStatus", "本機 AI 正在辨識尋人啟事上的外貌特徵…");
            Visible("SearchBack", false);
            Visible("Lens", true);

            if (!GameConfig.Current.recognition)
            {
                Text("SearchStatus", "離線展示，將顯示示範結局。");
                yield return new WaitForSecondsRealtime(1.1f);
                searching = false;
                yield return Reveal(target.Select(feature => feature.id).ToArray());
                yield break;
            }
            string[] findings = null;
            string error = null;
            float start = Time.unscaledTime;
            yield return LocalCaseAi.ReadPortrait(visionModel, catalog, submittedImage, (features, problem) =>
            {
                findings = features;
                error = problem;
            });
            float recognitionSeconds = Time.unscaledTime - start;
            while (Time.unscaledTime - start < 1.1f)
                yield return null;

            if (error != null)
            {
                searching = false;
                Text("SearchTitle", "比對暫停");
                Text("SearchStatus", error);
                sound.PauseSearch();
                Visible("Lens", false);
                Visible("SearchBack", true);
                yield break;
            }
            Text("SearchStatus", "正在依照你的草稿繪製華麗肖像…");
            if (generated != null) Destroy(generated);
            generated = null;
            if (GameConfig.Current.portraits)
                yield return LocalPortrait.Generate(submittedImage, findings, image => generated = image);
            searching = false;
            yield return Reveal(findings);
            Debug.Log($"SisterDemo reveal: recognition {recognitionSeconds:F1}s, total to verdict {Time.unscaledTime - start:F1}s.");
        }

        private void BackToBoard()
        {
            Show("Drawing");
            Text("DrawingFeedback", "");
            RefreshCall();
        }

        private Texture2D generated;
        private IEnumerator Reveal(string[] findings)
        {
            bool[] matches = findings.Select((id, i) => id == target[i].id).ToArray();
            int correct = matches.Count(match => match);
            int score = correct * 100 / matches.Length;
            bool success = score >= 75;
            string reaction = success ? "這就是我妹妹！" : "這真的是我妹妹嗎？";

            var candidateInk = Ui<VisualElement>("CandidateInk");
            var candidateRender = Ui<VisualElement>("CandidateRender");
            candidateInk.style.backgroundImage = new StyleBackground(playerInk);
            candidateInk.style.opacity = 1;
            candidateRender.style.opacity = 0;
            candidateRender.Clear();
            candidateRender.EnableInClassList("generated-head", generated != null);
            candidateRender.style.backgroundImage = generated != null ? new StyleBackground(generated) : StyleKeyword.None;
            bool rendered = GameConfig.Current.portraits && (generated != null || RevealPortrait.Populate(candidateRender, findings));
            Text("PortraitMode", !GameConfig.Current.recognition ? "離線展示・未進行 AI 辨識" :
                !GameConfig.Current.portraits ? "AI 辨識・玩家原稿" : generated != null ? "AI 繪製" :
                rendered ? "生圖失敗・使用分層立繪" : "生圖失敗・保留原稿");
            var portrait = Ui<VisualElement>("TargetArt");
            portrait.Clear();
            AddFeatureLayer(portrait, "face");
            foreach (var feature in target)
                AddFeatureLayer(portrait, feature.id);

            Visible("TargetCard", false);
            Visible("Verdict", false);
            sound.PauseSearch();
            sound.Cue(12);
            yield return new WaitForSecondsRealtime(.78f);
            Show("Result");
            yield return new WaitForSecondsRealtime(.65f);

            if (rendered)
            {
                sound.Cue(14, .27f);
                const float duration = .78f;
                for (float elapsed = 0; elapsed < duration; elapsed += Time.unscaledDeltaTime)
                {
                    float blend = Mathf.SmoothStep(0, 1, elapsed / duration);
                    candidateInk.style.opacity = 1 - blend;
                    candidateRender.style.opacity = blend;
                    yield return null;
                }
                candidateInk.style.opacity = 0;
                candidateRender.style.opacity = 1;
            }

            sound.Cue(3);
            Visible("TargetCard", true);
            yield return new WaitForSecondsRealtime(.55f);

            Text("Outcome", success ? "尋親成功" : "尋親失敗");
            Text("Reaction", $"「{reaction}」");
            Text("Score", $"相似度 {score}%");
            string matched = string.Join("、", catalog.groups.Where((_, i) => matches[i]).Select(group => group.name));
            Text("MatchDetails", correct == 0 ? "符合 0 項外貌特徵" : $"符合 {correct} / {matches.Length} 項｜{matched}");
            if (!GameConfig.Current.recognition)
            {
                Text("Outcome", "示範結局");
                Text("Score", "離線展示");
                Text("MatchDetails", "未評分・僅供體驗");
            }
            if (success) sound.Cue(13);
            else sound.Scratch();
            Visible("Verdict", true);
            yield return new WaitForSecondsRealtime(success ? .33f : .93f);
            if (screen?.name == "Result") voice.Speak(reaction);
        }

        private static void AddFeatureLayer(VisualElement portrait, string asset)
        {
            var layer = new VisualElement { pickingMode = PickingMode.Ignore };
            layer.AddToClassList("target-layer");
            layer.style.backgroundImage = new StyleBackground(Resources.Load<Texture2D>($"Demo/Features/{asset}"));
            portrait.Add(layer);
        }

        private void Update()
        {
            if (!searching)
                return;
            float t = Time.unscaledTime * 2.5f;
            VisualElement lens = Ui<VisualElement>("Lens");
            lens.style.left = 112 + Mathf.Cos(t) * 82;
            lens.style.top = 99 + Mathf.Sin(t * 1.25f) * 65;
        }

        private void OnDestroy()
        {
            if (generated != null) Destroy(generated);
            PlayerPrefs.Save();
            board?.Dispose();
            if (playerInk != null) Destroy(playerInk);
            if (bodyFont != null) Destroy(bodyFont);
            if (titleFont != null) Destroy(titleFont);
        }
    }
}
