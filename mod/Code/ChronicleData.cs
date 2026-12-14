using System.Collections.Generic;

namespace WorldBoxGazette
{
    /// <summary>One recorded world event. Fields hold the names and numbers the writers fill into text.</summary>
    public class GazetteEvent
    {
        public int id;
        public string type;
        public int year;
        public double time;
        /// <summary>1 = minor, 2 = notable, 3 = major, 4 = world-shaking.</summary>
        public int importance;
        public Dictionary<string, string> fields = new Dictionary<string, string>();
        public bool published;

        public string Get(string pKey, string pFallback = "")
        {
            return fields != null && fields.TryGetValue(pKey, out string value) && !string.IsNullOrEmpty(value) ? value : pFallback;
        }
    }

    public class GazetteArticle
    {
        public List<int> event_ids = new List<int>();
        public string headline;
        public string body;
        public bool brief;
        /// <summary>"template" or "llm".</summary>
        public string writer = "template";
    }

    public class GazetteEdition
    {
        public int number;
        public int year_from;
        public int year_to;
        public List<GazetteArticle> articles = new List<GazetteArticle>();
        /// <summary>Empty when not sent; otherwise "pending", "done", or an error message.</summary>
        public string llm_status = "";
    }

    public class PlagueState
    {
        public bool active;
        public long peak;
        public long last_reported;
        public long deaths_at_start;
        public int start_year;
    }

    /// <summary>Everything the gazette keeps for one world. Saved as gazette_chronicle.json in the world's save folder.</summary>
    public class ChronicleData
    {
        public int format = 1;
        public int next_event_id = 1;
        /// <summary>Year the last edition was printed; -1 until the chronicle first sees the world's clock.</summary>
        public int last_edition_year = -1;
        public List<GazetteEvent> events = new List<GazetteEvent>();
        public List<GazetteEdition> editions = new List<GazetteEdition>();
        /// <summary>Kingdom id -> (king name, year crowned), for succession and reign stories.</summary>
        public Dictionary<long, KingRecord> kings = new Dictionary<long, KingRecord>();
        /// <summary>Actor id -> highest kill milestone already reported.</summary>
        public Dictionary<long, int> kill_milestones = new Dictionary<long, int>();
        public PlagueState plague = new PlagueState();
    }

    public class KingRecord
    {
        public string name;
        public int crowned_year;
    }
}
