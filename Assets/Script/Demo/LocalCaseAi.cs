using System;
using System.Collections;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using UnityEngine;

namespace SisterDemo
{
    internal static class LocalCaseAi
    {
        public const string ClueModel = "qwen3.5:4b";
        public const string VisionModel = "gemma4:12b";
        private static string ChatUrl => GameConfig.Current.ollamaUrl.TrimEnd('/') + "/api/chat";
        private static readonly HttpClient Client = new(new HttpClientHandler
        {
            AllowAutoRedirect = false,
            UseProxy = false
        })
        {
            Timeout = TimeSpan.FromSeconds(100)
        };

        [Serializable] private sealed class Message
        {
            public string role = "user";
            public string content;
            public string[] images;
        }

        [Serializable] private sealed class Options
        {
            public float temperature;
            public int num_ctx = 4096;
            public int num_predict = 512;
        }

        [Serializable] private sealed class Request
        {
            public string model;
            public int keep_alive = 0; // Leave VRAM available for the next portrait stage.
            public bool stream;
            public bool think;
            public string format = "json";
            public Message[] messages;
            public Options options;
        }

        [Serializable] private sealed class Response
        {
            public string error;
            public Message message;
        }

        [Serializable] private sealed class Clues { public string[] clues; }

        [Serializable] internal sealed class Findings
        {
            public string hair;
            public string eyes;
            public string mouth;
            public string mark;

            public string[] InOrder() => new[] { hair, eyes, mouth, mark };
        }

        public static IEnumerator WriteClues(
            string model, CaseCatalog.Feature[] selected, Action<string[], string> complete)
        {
            var prompt = new StringBuilder(
                "你是台灣狗血言情遊戲裡惜字如金的霸道總裁。你正在打電話請尋親媒人找妹妹。\n" +
                "依序把四條素材各改成一句自然的繁體中文語音台詞，每句約 15 到 36 字。\n" +
                "每句都得像他直接在對尋親媒人說話，有一點命令或評語。像「聽好了，那道線偏往一邊，這種事我只說一次。」\n" +
                "請保留足以讓人畫出來的形狀、數量和位置，但用暗示和比喻藏起答案的名稱。\n" +
                "每句只能描述該條，別增添外貌。方向照素材寫，不要對調。不要在台詞寫序號、英文或外貌類別。\n" +
                "只能回傳一個 JSON 物件，格式為 {\"clues\":[\"句一\",\"句二\",\"句三\",\"句四\"]}。素材如下。\n");
            for (int i = 0; i < selected.Length; i++)
            {
                CaseCatalog.Feature feature = selected[i];
                prompt.AppendLine($"{i + 1}. {feature.hint}。這句避開這些字：{string.Join("、", feature.directWords)}。");
            }

            string content = null;
            string error = null;
            for (int attempt = 0; attempt < 2; attempt++)
            {
                if (attempt == 1)
                    prompt.AppendLine("重新作答。請確實避開指定字詞，只傳回含有四個字串的 clues 陣列。");
                yield return Chat(model, prompt.ToString(), null, .55f, (value, problem) =>
                {
                    content = value;
                    error = problem;
                });
                if (error != null)
                    break;

                string[] clues = Parse<Clues>(content)?.clues;
                if (clues != null && clues.Length == selected.Length &&
                    clues.Select((line, i) => ValidClue(line, selected[i])).All(valid => valid))
                {
                    complete(clues.Select(line => line.Trim()).ToArray(), null);
                    yield break;
                }
            }
            complete(null, error ?? "AI 產生的線索未通過格式或劇透檢查，請重試。");
        }

        public static IEnumerator ReadPortrait(
            string model, CaseCatalog catalog, byte[] png, Action<string[], string> complete)
        {
            var prompt = new StringBuilder(
                "你負責辨識遊戲裡玩家畫的黑線簡筆頭像。四項分開看，只根據圖上看得清的線條。\n" +
                "請勿把一般的點眼、普通笑臉或紙上雜點當成特殊特徵。如果畫法模糊、沒有該項，或和選項不同，就填 unknown。\n" +
                "左右以看圖的人為準。線條歪或大小不一都可以，只看特徵。每個 key 只能選一個該類的 id 或 unknown。\n" +
                "只回傳 JSON 物件，固定四個 key，不附加文字。\n");
            string[] keys = { "hair", "eyes", "mouth", "mark" };
            for (int i = 0; i < keys.Length; i++)
            {
                var group = catalog.groups[i];
                prompt.AppendLine($"{keys[i]}（{group.name}）可選：" +
                    string.Join("，", group.options.Select(option => $"{option.id}={option.label}")) + "，unknown。");
            }
            prompt.AppendLine(
                "髮型獨立認定。臉的外輪廓不能當髮線。" +
                "如果頭頂只有少數分離的筆畫，看不出瀏海方向，也看不出頭髮明確的外輪廓，就填 unknown。");

            string content = null;
            string error = null;
            yield return Chat(model, prompt.ToString(), png, 0, (value, problem) =>
            {
                content = value;
                error = problem;
            });
            if (error != null)
            {
                complete(null, error);
                yield break;
            }

            string[] features = Parse<Findings>(content)?.InOrder();
            if (features == null || !features.Select((id, i) =>
                id == "unknown" || catalog.groups[i].options.Any(option => option.id == id)).All(valid => valid))
            {
                complete(null, "AI 辨識回覆格式不完整，畫作已保留，請再比對一次。");
                yield break;
            }
            complete(features, null);
        }

        private static bool ValidClue(string line, CaseCatalog.Feature feature)
        {
            if (string.IsNullOrWhiteSpace(line))
                return false;
            line = line.Trim();
            return line.Length >= 8 && line.Length <= 72 &&
                !line.Contains('\n') && line.TrimEnd('。', '！', '？') != feature.hint &&
                !feature.directWords.Any(word => line.Contains(word));
        }

        private static T Parse<T>(string json) where T : class
        {
            if (string.IsNullOrWhiteSpace(json))
                return null;
            try { return JsonUtility.FromJson<T>(json); }
            catch (ArgumentException) { return null; }
        }

        private static IEnumerator Chat(string model, string prompt, byte[] image, float temperature, Action<string, string> complete)
        {
            var message = new Message { content = prompt };
            if (image != null)
                message.images = new[] { Convert.ToBase64String(image) };
            var payload = new Request
            {
                model = model,
                messages = new[] { message },
                options = new Options { temperature = temperature }
            };
            using var cancellation = new CancellationTokenSource();
            using var body = new StringContent(JsonUtility.ToJson(payload), Encoding.UTF8, "application/json");
            var post = Client.PostAsync(ChatUrl, body, cancellation.Token);
            try
            {
                while (!post.IsCompleted)
                    yield return null;
            }
            finally
            {
                if (!post.IsCompleted)
                    cancellation.Cancel();
            }
            if (post.IsCanceled || post.IsFaulted)
            {
                Debug.LogWarning($"SisterDemo: {model} / {post.Exception?.GetBaseException().Message ?? "Timeout"}");
                complete(null, $"本機 AI 暫時無法回應（{model}），請確認 Ollama 已啟動後重試。");
                yield break;
            }

            using HttpResponseMessage status = post.Result;
            // PostAsync completes after buffering the body.
            Response response = Parse<Response>(status.Content.ReadAsStringAsync().GetAwaiter().GetResult());
            if (!status.IsSuccessStatusCode)
            {
                string detail = response?.error ?? status.ReasonPhrase;
                Debug.LogWarning($"SisterDemo: {model} / {detail}");
                complete(null, status.StatusCode == HttpStatusCode.NotFound
                    ? $"找不到本機模型 {model}，請在 Ollama 下載或於設定切換。"
                    : $"本機 AI 暫時無法回應（{model}），請確認 Ollama 已啟動後重試。");
                yield break;
            }
            if (string.IsNullOrWhiteSpace(response?.message?.content))
            {
                complete(null, "本機 AI 回覆空白，請重試。");
                yield break;
            }
            complete(response.message.content, null);
        }
    }
}
