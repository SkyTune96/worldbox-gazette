using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using UnityEngine;
using UnityEngine.Networking;

namespace WorldBoxGazette
{
    /// <summary>
    /// Optional tabloid rewriting through an OpenAI-compatible chat completions endpoint (llama.cpp's llama-server,
    /// Ollama, LM Studio...). Editions are always printed with template text first; a successful reply replaces the
    /// full articles' headline and body. On any failure the template text simply stays.
    /// </summary>
    public class LlmWriter
    {
        private readonly MonoBehaviour _host;
        private readonly Queue<GazetteEdition> _queue = new Queue<GazetteEdition>();
        private bool _busy;

        public string LastError { get; private set; } = "";

        public LlmWriter(MonoBehaviour pHost)
        {
            _host = pHost;
        }

        public bool Busy => _busy || _queue.Count > 0;

        public void Enqueue(GazetteEdition pEdition)
        {
            if (pEdition == null || pEdition.articles.All(a => a.brief))
            {
                return;
            }
            pEdition.llm_status = "pending";
            Chronicle.MarkChanged();
            _queue.Enqueue(pEdition);
            if (!_busy)
            {
                _host.StartCoroutine(Run());
            }
        }

        private IEnumerator Run()
        {
            _busy = true;
            while (_queue.Count > 0)
            {
                GazetteEdition edition = _queue.Dequeue();
                yield return Rewrite(edition);
                Chronicle.MarkChanged();
            }
            _busy = false;
        }

        private IEnumerator Rewrite(GazetteEdition pEdition)
        {
            LlmSettings settings = Gazette.Settings.llm;
            List<GazetteArticle> targets = pEdition.articles.Where(a => !a.brief && a.event_ids.Count > 0).ToList();
            string body = BuildRequest(pEdition, targets, settings);
            Gazette.LogInfo("LLM: sending edition " + pEdition.number + " (" + targets.Count + " articles) to " + settings.endpoint);
            float started = Time.realtimeSinceStartup;

            using (UnityWebRequest request = new UnityWebRequest(settings.endpoint, "POST"))
            {
                request.uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(body));
                request.downloadHandler = new DownloadHandlerBuffer();
                request.SetRequestHeader("Content-Type", "application/json");
                if (!string.IsNullOrEmpty(settings.api_key))
                {
                    request.SetRequestHeader("Authorization", "Bearer " + settings.api_key);
                }
                request.timeout = Math.Max(5, settings.timeout_seconds);
                yield return request.SendWebRequest();

                float seconds = Time.realtimeSinceStartup - started;
                if (request.result != UnityWebRequest.Result.Success)
                {
                    Fail(pEdition, "unreachable (" + request.error + ")" + Snippet(request.downloadHandler?.text));
                    yield break;
                }
                try
                {
                    int applied = Apply(pEdition, targets, request.downloadHandler.text);
                    if (applied == 0)
                    {
                        Fail(pEdition, "reply had no usable articles");
                    }
                    else
                    {
                        pEdition.llm_status = "done";
                        LastError = "";
                        Gazette.LogInfo("LLM: rewrote " + applied + "/" + targets.Count + " articles of edition " + pEdition.number + " in " + seconds.ToString("0.0") + "s");
                    }
                }
                catch (Exception e)
                {
                    Fail(pEdition, "bad reply (" + e.Message + ")" + Snippet(request.downloadHandler.text));
                }
            }
        }

        private void Fail(GazetteEdition pEdition, string pReason)
        {
            // An edition that already holds LLM text from an earlier pass keeps it and stays marked as rewritten.
            pEdition.llm_status = pEdition.articles.Any(a => a.writer == "llm") ? "done" : "failed: " + pReason;
            LastError = pReason;
            Gazette.LogWarning("LLM: edition " + pEdition.number + " kept template text, " + pReason);
        }

        private static string Snippet(string pText)
        {
            if (string.IsNullOrEmpty(pText))
            {
                return "";
            }
            pText = pText.Replace("\n", " ");
            return " :: " + (pText.Length > 300 ? pText.Substring(0, 300) + "..." : pText);
        }

        private static string BuildRequest(GazetteEdition pEdition, List<GazetteArticle> pTargets, LlmSettings pSettings)
        {
            JArray events = new JArray();
            foreach (GazetteArticle article in pTargets)
            {
                GazetteEvent ev = Chronicle.FindEvent(article.event_ids[0]);
                if (ev == null)
                {
                    continue;
                }
                events.Add(new JObject
                {
                    ["id"] = ev.id,
                    ["type"] = ev.type,
                    ["year"] = ev.year,
                    ["facts"] = JObject.FromObject(ev.fields),
                    ["plain_headline"] = article.headline
                });
            }

            string system =
                "You are the editor of The WorldBox Gazette, the only newspaper of a fantasy world watched over by gods. " +
                "Write in the style of " + pSettings.style + ". " +
                "Use the names and numbers in the facts exactly. You may invent colour, rumours and quotes from bystanders, " +
                "but never invent new deaths, wars, kingdoms or outcomes, and give no one a title or role the facts do not give them. " +
                "Keep it suitable for all ages. Reply with JSON only.";
            string user =
                (pSettings.disable_thinking ? "/no_think\n" : "") +
                "Edition " + pEdition.number + ", covering years " + pEdition.year_from + " to " + pEdition.year_to + ".\n" +
                "Events (one article each):\n" + events.ToString(Formatting.None) + "\n\n" +
                "Reply exactly in this shape: {\"articles\":[{\"id\":<event id>,\"headline\":\"<at most 10 words>\",\"body\":\"<2 to 4 sentences>\"}]}";

            JObject request = new JObject
            {
                ["model"] = pSettings.model,
                ["temperature"] = pSettings.temperature,
                ["max_tokens"] = pSettings.max_tokens,
                ["stream"] = false,
                ["messages"] = new JArray
                {
                    new JObject { ["role"] = "system", ["content"] = system },
                    new JObject { ["role"] = "user", ["content"] = user }
                }
            };
            if (pSettings.json_mode)
            {
                request["response_format"] = new JObject { ["type"] = "json_object" };
            }
            if (pSettings.disable_thinking)
            {
                request["chat_template_kwargs"] = new JObject { ["enable_thinking"] = false };
            }
            return request.ToString(Formatting.None);
        }

        private static readonly Regex ThinkBlock = new Regex(@"<think>.*?</think>", RegexOptions.Singleline | RegexOptions.IgnoreCase);

        /// <summary>Parses the chat reply and copies headline/body onto matching articles. Returns how many were replaced.</summary>
        public static int Apply(GazetteEdition pEdition, List<GazetteArticle> pTargets, string pResponse)
        {
            JObject response = JObject.Parse(pResponse);
            string content = (string)response.SelectToken("choices[0].message.content") ?? "";
            content = ThinkBlock.Replace(content, "").Trim();
            int start = content.IndexOf('{');
            int end = content.LastIndexOf('}');
            if (start < 0 || end <= start)
            {
                throw new FormatException("no JSON object in the reply");
            }
            JObject parsed = JObject.Parse(content.Substring(start, end - start + 1));
            JArray articles = parsed["articles"] as JArray;
            if (articles == null)
            {
                throw new FormatException("no 'articles' array");
            }

            int applied = 0;
            HashSet<GazetteArticle> done = new HashSet<GazetteArticle>();
            for (int i = 0; i < articles.Count; i++)
            {
                JObject item = articles[i] as JObject;
                if (item == null)
                {
                    continue;
                }
                string headline = Clean((string)item["headline"]);
                string body = Clean((string)item["body"]);
                if (headline.Length == 0 || body.Length == 0)
                {
                    continue;
                }
                GazetteArticle target = null;
                int? id = (int?)item["id"];
                if (id.HasValue)
                {
                    target = pTargets.FirstOrDefault(a => a.event_ids.Contains(id.Value));
                }
                if (target == null && !id.HasValue && i < pTargets.Count)
                {
                    target = pTargets[i];
                }
                if (target == null || !done.Add(target))
                {
                    continue;
                }
                target.headline = headline;
                target.body = body;
                target.writer = "llm";
                applied++;
            }
            return applied;
        }

        private static string Clean(string pText)
        {
            if (string.IsNullOrEmpty(pText))
            {
                return "";
            }
            // Unity's legacy Text has rich text on; strip any tags the model adds.
            return Regex.Replace(pText, "<[^>]+>", "").Trim();
        }
    }
}
