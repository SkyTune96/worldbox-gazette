using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;

namespace WorldBoxGazette
{
    /// <summary>The running world's chronicle: records events, prints editions, saves next to the world.</summary>
    public static class Chronicle
    {
        public const string FILE_NAME = "gazette_chronicle.json";

        private static readonly object _lock = new object();

        public static ChronicleData Data { get; private set; } = new ChronicleData();

        /// <summary>Bumped whenever editions change so the panel knows to redraw.</summary>
        public static int Revision { get; private set; }

        public static event Action<GazetteEdition> EditionPrinted;

        public static void MarkChanged()
        {
            Revision++;
        }

        public static bool CanRecord()
        {
            return Config.game_loaded && World.world != null && !SmoothLoader.isLoading();
        }

        public static int CurrentYear()
        {
            try
            {
                return Date.getCurrentYear();
            }
            catch
            {
                return 0;
            }
        }

        public static GazetteEvent Record(string pType, int pImportance, params string[] pKeyValues)
        {
            if (!CanRecord())
            {
                return null;
            }
            GazetteEvent ev = new GazetteEvent
            {
                type = pType,
                importance = Math.Max(1, Math.Min(4, pImportance)),
                year = CurrentYear(),
                time = World.world.getCurWorldTime()
            };
            for (int i = 0; i + 1 < pKeyValues.Length; i += 2)
            {
                if (!string.IsNullOrEmpty(pKeyValues[i + 1]))
                {
                    ev.fields[pKeyValues[i]] = pKeyValues[i + 1];
                }
            }
            lock (_lock)
            {
                ev.id = Data.next_event_id++;
                Data.events.Add(ev);
                int max = Gazette.Settings.max_stored_events;
                if (max > 0 && Data.events.Count > max)
                {
                    Data.events.RemoveRange(0, Data.events.Count - max);
                }
            }
            Gazette.LogDebug("event " + ev.type + " y" + ev.year + " " + string.Join(", ", ev.fields.Select(kv => kv.Key + "=" + kv.Value)));
            MarkChanged();
            return ev;
        }

        public static List<GazetteEvent> PendingEvents()
        {
            lock (_lock)
            {
                return Data.events.Where(e => !e.published).ToList();
            }
        }

        /// <summary>Called every frame from the mod behaviour; prints an edition when one is due.</summary>
        public static void CheckEditionDue()
        {
            if (!CanRecord())
            {
                return;
            }
            int year = CurrentYear();
            if (Data.last_edition_year < 0)
            {
                // First look at this world (it may already be centuries old): start the edition cycle now.
                Data.last_edition_year = year;
            }
            if (year < Data.last_edition_year)
            {
                // Clock went backwards (new world without a reset); start the cycle again.
                Data.last_edition_year = year;
            }
            List<GazetteEvent> pending = PendingEvents();
            if (pending.Count == 0)
            {
                return;
            }
            GazetteConfig settings = Gazette.Settings;
            bool yearsPassed = year - Data.last_edition_year >= Math.Max(1, settings.edition_every_years);
            bool bigNews = pending.Count(e => e.importance >= settings.article_min_importance) >= Math.Max(1, settings.print_early_after_major_events);
            if (yearsPassed || bigNews)
            {
                PrintEdition();
            }
        }

        /// <summary>Turns all unpublished events into a new edition (template text), then hands it to the LLM if enabled.</summary>
        public static GazetteEdition PrintEdition()
        {
            List<GazetteEvent> pending = PendingEvents();
            if (pending.Count == 0)
            {
                return null;
            }
            int year = CurrentYear();
            GazetteEdition edition = TemplateWriter.WriteEdition(pending, Gazette.Settings);
            lock (_lock)
            {
                edition.number = Data.editions.Count + 1;
                edition.year_from = pending.Min(e => e.year);
                edition.year_to = Math.Max(year, pending.Max(e => e.year));
                foreach (GazetteEvent ev in pending)
                {
                    ev.published = true;
                }
                Data.editions.Add(edition);
                Data.last_edition_year = year;
            }
            Gazette.LogInfo("Printed edition " + edition.number + " (" + pending.Count + " events, years " + edition.year_from + "-" + edition.year_to + ")");
            MarkChanged();
            EditionPrinted?.Invoke(edition);
            return edition;
        }

        public static GazetteEvent FindEvent(int pId)
        {
            lock (_lock)
            {
                return Data.events.FirstOrDefault(e => e.id == pId);
            }
        }

        /// <summary>Fresh chronicle for a new or cleared world.</summary>
        public static void Reset()
        {
            lock (_lock)
            {
                Data = new ChronicleData();
            }
            MarkChanged();
        }

        public static void SaveTo(string pFolder)
        {
            if (string.IsNullOrEmpty(pFolder))
            {
                return;
            }
            try
            {
                string json;
                lock (_lock)
                {
                    json = JsonConvert.SerializeObject(Data, Formatting.Indented);
                }
                Directory.CreateDirectory(pFolder);
                string path = Path.Combine(pFolder, FILE_NAME);
                string tmp = path + ".tmp";
                File.WriteAllText(tmp, json);
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
                File.Move(tmp, path);
                Gazette.LogInfo("Saved chronicle (" + Data.events.Count + " events, " + Data.editions.Count + " editions) to " + path);
            }
            catch (Exception e)
            {
                Gazette.LogWarning("Could not save chronicle to " + pFolder + ": " + e.Message);
            }
        }

        public static void LoadFrom(string pFolder)
        {
            Reset();
            if (string.IsNullOrEmpty(pFolder))
            {
                return;
            }
            string path = Path.Combine(pFolder, FILE_NAME);
            if (!File.Exists(path))
            {
                Gazette.LogInfo("No chronicle in " + pFolder + "; starting a fresh one");
                return;
            }
            try
            {
                ChronicleData data = JsonConvert.DeserializeObject<ChronicleData>(File.ReadAllText(path));
                if (data != null)
                {
                    lock (_lock)
                    {
                        Data = data;
                        Data.events = Data.events ?? new List<GazetteEvent>();
                        Data.editions = Data.editions ?? new List<GazetteEdition>();
                        Data.kings = Data.kings ?? new Dictionary<long, KingRecord>();
                        Data.kill_milestones = Data.kill_milestones ?? new Dictionary<long, int>();
                        Data.plague = Data.plague ?? new PlagueState();
                        // An LLM request cut off by quitting will never finish.
                        foreach (GazetteEdition edition in Data.editions.Where(e => e.llm_status == "pending"))
                        {
                            edition.llm_status = "interrupted";
                        }
                    }
                    Gazette.LogInfo("Loaded chronicle (" + Data.events.Count + " events, " + Data.editions.Count + " editions) from " + path);
                }
            }
            catch (Exception e)
            {
                Gazette.LogWarning("Could not read chronicle " + path + ": " + e.Message);
            }
            MarkChanged();
        }
    }
}
