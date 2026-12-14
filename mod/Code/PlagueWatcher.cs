using System.Collections.Generic;
using System.Linq;

namespace WorldBoxGazette
{
    /// <summary>
    /// The game has no "plague started" log line, so this polls the number of creatures carrying the
    /// plague trait and reports outbreaks, big spreads and the end of an epidemic.
    /// </summary>
    public static class PlagueWatcher
    {
        private const float INTERVAL_SECONDS = 4f;
        private static float _timer;

        public static void Tick(float pDeltaTime)
        {
            _timer -= pDeltaTime;
            if (_timer > 0f)
            {
                return;
            }
            _timer = INTERVAL_SECONDS;
            if (!Chronicle.CanRecord())
            {
                return;
            }
            EventHooks.Safe("PlagueWatcher", Poll);
        }

        private static void Poll()
        {
            List<Actor> units = World.world.units.getSimpleList();
            int infected = 0;
            Dictionary<string, int> byKingdom = new Dictionary<string, int>();
            for (int i = 0; i < units.Count; i++)
            {
                Actor actor = units[i];
                if (actor == null || !actor.isAlive() || !actor.hasTrait("plague"))
                {
                    continue;
                }
                infected++;
                Kingdom kingdom = actor.kingdom;
                if (kingdom != null && kingdom.isCiv())
                {
                    byKingdom.TryGetValue(kingdom.name, out int n);
                    byKingdom[kingdom.name] = n + 1;
                }
            }
            string worst = byKingdom.Count > 0 ? byKingdom.OrderByDescending(kv => kv.Value).First().Key : "";
            long deaths = World.world.map_stats.deaths_plague;
            PlagueState state = Chronicle.Data.plague;
            int threshold = System.Math.Max(1, Gazette.Settings.plague_outbreak_threshold);

            if (!state.active)
            {
                if (infected >= threshold)
                {
                    state.active = true;
                    state.peak = infected;
                    state.last_reported = infected;
                    state.deaths_at_start = deaths;
                    state.start_year = Chronicle.CurrentYear();
                    Chronicle.Record("plague_outbreak", 3, "infected", infected.ToString(), "kingdom", worst);
                }
                return;
            }

            if (infected > state.peak)
            {
                state.peak = infected;
            }
            if (infected >= 30 && infected >= state.last_reported * 2)
            {
                state.last_reported = infected;
                Chronicle.Record("plague_spreading", 3, "infected", infected.ToString(), "deaths", (deaths - state.deaths_at_start).ToString(), "kingdom", worst);
            }
            if (infected == 0)
            {
                state.active = false;
                Chronicle.Record("plague_ended", 3,
                    "peak", state.peak.ToString(),
                    "deaths", (deaths - state.deaths_at_start).ToString(),
                    "years", (Chronicle.CurrentYear() - state.start_year).ToString());
            }
        }
    }
}
