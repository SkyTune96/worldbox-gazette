using System;
using System.IO;
using Newtonsoft.Json;

namespace WorldBoxGazette
{
    /// <summary>Settings read from gazette_config.json in the mod folder. Missing keys keep their defaults.</summary>
    public class GazetteConfig
    {
        /// <summary>Key that opens and closes the gazette (UnityEngine.KeyCode name).</summary>
        public string hotkey = "J";

        /// <summary>A new edition is printed after this many in-game years, if anything happened.</summary>
        public int edition_every_years = 5;

        /// <summary>Print early once this many important (non-brief) events are waiting.</summary>
        public int print_early_after_major_events = 6;

        /// <summary>Events at or above this importance (1-4) get a full article; the rest go to "In Brief".</summary>
        public int article_min_importance = 3;

        /// <summary>Most full articles per edition; extra events drop to "In Brief".</summary>
        public int max_articles_per_edition = 6;

        /// <summary>Record every new city (can be chatty in big worlds).</summary>
        public bool record_new_cities = true;

        /// <summary>A creature's kill count crossing one of these makes the news.</summary>
        public int[] kill_milestones = { 10, 25, 50, 100, 250, 500, 1000 };

        /// <summary>Plague counts as an outbreak once this many creatures carry it.</summary>
        public int plague_outbreak_threshold = 8;

        /// <summary>Oldest events are dropped from the save file beyond this count.</summary>
        public int max_stored_events = 3000;

        public LlmSettings llm = new LlmSettings();

        [JsonIgnore] public string LoadedFrom;

        public static GazetteConfig Load(string pModFolder)
        {
            string path = Path.Combine(pModFolder, "gazette_config.json");
            GazetteConfig config = new GazetteConfig();
            try
            {
                if (File.Exists(path))
                {
                    JsonConvert.PopulateObject(File.ReadAllText(path), config);
                }
                else
                {
                    File.WriteAllText(path, JsonConvert.SerializeObject(config, Formatting.Indented));
                }
            }
            catch (Exception e)
            {
                Gazette.LogWarning("Could not read " + path + ", using defaults: " + e.Message);
            }
            config.LoadedFrom = path;
            return config;
        }
    }

    public class LlmSettings
    {
        /// <summary>When true, each new edition is also sent to the endpoint for tabloid rewriting.</summary>
        public bool enabled = false;

        /// <summary>OpenAI-compatible chat completions URL (llama.cpp llama-server, Ollama, LM Studio...).</summary>
        public string endpoint = "http://127.0.0.1:8080/v1/chat/completions";

        public string model = "qwen3.6-35b-a3b-abliterated";
        public string api_key = "";
        public float temperature = 0.9f;
        public int max_tokens = 1800;
        public int timeout_seconds = 120;

        /// <summary>Ask the server for a JSON object reply (response_format). Turn off if the server rejects it.</summary>
        public bool json_mode = true;

        /// <summary>Asks Qwen3-style models to skip their thinking block, which saves time and tokens.</summary>
        public bool disable_thinking = true;

        public string style = "a sensational, gossipy tabloid with puns, dramatic quotes from made-up bystanders and breathless exclamation marks";
    }
}
