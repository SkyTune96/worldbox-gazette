using System;
using System.Collections.Generic;
using System.Linq;
using HarmonyLib;

namespace WorldBoxGazette
{
    /// <summary>
    /// Harmony patches that turn game events into chronicle entries. Most piggyback on WorldLog, the game's own
    /// history feed, using prefixes so the kingdoms and units involved still exist when we read them.
    /// Every hook is wrapped so a failure here can never break the game's own code path.
    /// </summary>
    public static class EventHooks
    {
        private static readonly HashSet<string> _reportedErrors = new HashSet<string>();

        public static void Apply(Harmony pHarmony)
        {
            pHarmony.PatchAll(typeof(EventHooks).Assembly);
        }

        internal static void Safe(string pWhere, Action pAction)
        {
            try
            {
                pAction();
            }
            catch (Exception e)
            {
                if (_reportedErrors.Add(pWhere))
                {
                    Gazette.LogWarning("Hook " + pWhere + " failed (reported once): " + e);
                }
            }
        }

        // ---- helpers ----

        internal static string Name(Kingdom pKingdom)
        {
            return pKingdom?.name ?? "";
        }

        internal static string Name(Actor pActor)
        {
            return pActor == null ? "" : pActor.getName();
        }

        internal static string Species(ActorAsset pAsset)
        {
            if (pAsset == null)
            {
                return "";
            }
            try
            {
                string translated = pAsset.getTranslatedName();
                if (!string.IsNullOrEmpty(translated) && !translated.Contains("_"))
                {
                    return translated;
                }
            }
            catch
            {
                // fall through to the id
            }
            return Pretty(pAsset.id);
        }

        internal static string Species(Kingdom pKingdom)
        {
            try
            {
                return Species(pKingdom?.getActorAsset());
            }
            catch
            {
                return "";
            }
        }

        internal static string Pretty(string pId)
        {
            if (string.IsNullOrEmpty(pId))
            {
                return "";
            }
            string s = pId.Replace('_', ' ').Trim();
            return s.Length == 0 ? s : char.ToUpper(s[0]) + s.Substring(1);
        }

        internal static string Years(double pCreatedTime)
        {
            try
            {
                return Date.getYearsSince(pCreatedTime).ToString();
            }
            catch
            {
                return "";
            }
        }

        internal static string JoinNames(IEnumerable<Kingdom> pKingdoms)
        {
            List<string> names = pKingdoms?.Where(k => k != null).Select(k => k.name).Where(n => !string.IsNullOrEmpty(n)).Distinct().ToList() ?? new List<string>();
            if (names.Count == 0)
            {
                return "";
            }
            if (names.Count == 1)
            {
                return names[0];
            }
            return string.Join(", ", names.Take(names.Count - 1)) + " and " + names[names.Count - 1];
        }

        internal static void RememberKing(Kingdom pKingdom, Actor pKing)
        {
            if (pKingdom == null || pKing == null)
            {
                return;
            }
            Chronicle.Data.kings[pKingdom.getID()] = new KingRecord { name = pKing.getName(), crowned_year = Chronicle.CurrentYear() };
        }

        /// <summary>Keeps a dead king on record (if we never saw the crowning) so the next crowning reads as a succession.</summary>
        internal static void RememberFallenKing(Kingdom pKingdom, Actor pKing)
        {
            if (pKingdom == null || pKing == null || LastKing(pKingdom) != null)
            {
                return;
            }
            Chronicle.Data.kings[pKingdom.getID()] = new KingRecord { name = pKing.getName(), crowned_year = -1 };
        }

        internal static KingRecord LastKing(Kingdom pKingdom)
        {
            if (pKingdom == null)
            {
                return null;
            }
            Chronicle.Data.kings.TryGetValue(pKingdom.getID(), out KingRecord record);
            return record;
        }
    }

    // ---------------- kingdoms ----------------

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logNewKingdom))]
    internal static class Patch_NewKingdom
    {
        private static void Prefix(Kingdom pKingdom)
        {
            EventHooks.Safe("logNewKingdom", () =>
            {
                Chronicle.Record("kingdom_new", 3,
                    "kingdom", EventHooks.Name(pKingdom),
                    "species", EventHooks.Species(pKingdom),
                    "king", EventHooks.Name(pKingdom.king),
                    "capital", pKingdom.capital?.name);
                EventHooks.RememberKing(pKingdom, pKingdom.king);
            });
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logKingdomDestroyed))]
    internal static class Patch_KingdomDestroyed
    {
        private static void Prefix(Kingdom pKingdom)
        {
            EventHooks.Safe("logKingdomDestroyed", () =>
            {
                Chronicle.Record("kingdom_destroyed", 4,
                    "kingdom", EventHooks.Name(pKingdom),
                    "species", EventHooks.Species(pKingdom),
                    "age", EventHooks.Years(pKingdom.data.created_time));
                Chronicle.Data.kings.Remove(pKingdom.getID());
            });
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logShatteredCrown))]
    internal static class Patch_ShatteredCrown
    {
        private static void Prefix(Kingdom pKingdom)
        {
            EventHooks.Safe("logShatteredCrown", () =>
                Chronicle.Record("kingdom_shattered", 3, "kingdom", EventHooks.Name(pKingdom), "species", EventHooks.Species(pKingdom)));
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logFracturedKingdom))]
    internal static class Patch_FracturedKingdom
    {
        private static void Prefix(Kingdom pKingdom)
        {
            EventHooks.Safe("logFracturedKingdom", () =>
                Chronicle.Record("kingdom_fractured", 3, "kingdom", EventHooks.Name(pKingdom), "species", EventHooks.Species(pKingdom)));
        }
    }

    // ---------------- kings ----------------

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logNewKing))]
    internal static class Patch_NewKing
    {
        private static void Prefix(Kingdom pKingdom)
        {
            EventHooks.Safe("logNewKing", () =>
            {
                Actor king = pKingdom.king;
                KingRecord previous = EventHooks.LastKing(pKingdom);
                bool succession = previous != null && previous.name != EventHooks.Name(king);
                Chronicle.Record(succession ? "king_succession" : "king_new", succession ? 3 : 2,
                    "kingdom", EventHooks.Name(pKingdom),
                    "king", EventHooks.Name(king),
                    "previous_king", succession ? previous.name : "",
                    "king_age", king?.getAge().ToString(),
                    "species", EventHooks.Species(pKingdom));
                EventHooks.RememberKing(pKingdom, king);
            });
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logKingDead))]
    internal static class Patch_KingDead
    {
        private static void Prefix(Kingdom pKingdom, Actor pActor)
        {
            EventHooks.Safe("logKingDead", () =>
            {
                KingRecord record = EventHooks.LastKing(pKingdom);
                string reign = record != null && record.crowned_year >= 0 && record.name == EventHooks.Name(pActor) ? (Chronicle.CurrentYear() - record.crowned_year).ToString() : "";
                Chronicle.Record("king_dead", 3,
                    "kingdom", EventHooks.Name(pKingdom),
                    "king", EventHooks.Name(pActor),
                    "age", pActor?.getAge().ToString(),
                    "reign", reign);
                EventHooks.RememberFallenKing(pKingdom, pActor);
            });
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logKingMurder))]
    internal static class Patch_KingMurder
    {
        private static void Prefix(Kingdom pKingdom, Actor pActor, Actor pAttacker)
        {
            EventHooks.Safe("logKingMurder", () =>
            {
                Kingdom killerKingdom = pAttacker?.kingdom;
                bool betrayal = killerKingdom != null && killerKingdom == pKingdom;
                Chronicle.Record(betrayal ? "king_assassinated" : "king_killed", 4,
                    "kingdom", EventHooks.Name(pKingdom),
                    "king", EventHooks.Name(pActor),
                    "killer", EventHooks.Name(pAttacker),
                    "killer_species", EventHooks.Species(pAttacker?.asset),
                    "killer_kingdom", killerKingdom != null && killerKingdom.isCiv() ? killerKingdom.name : "",
                    "age", pActor?.getAge().ToString());
                EventHooks.RememberFallenKing(pKingdom, pActor);
            });
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logKingLeft))]
    internal static class Patch_KingLeft
    {
        private static void Prefix(Kingdom pKingdom, Actor pActor)
        {
            EventHooks.Safe("logKingLeft", () =>
                Chronicle.Record("king_left", 2, "kingdom", EventHooks.Name(pKingdom), "king", EventHooks.Name(pActor)));
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logKingFledCapital))]
    internal static class Patch_KingFledCapital
    {
        private static void Prefix(Kingdom pKingdom, Actor pActor)
        {
            EventHooks.Safe("logKingFledCapital", () =>
                Chronicle.Record("king_fled", 2, "kingdom", EventHooks.Name(pKingdom), "king", EventHooks.Name(pActor), "city", pKingdom.capital?.name));
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logKingFledCity))]
    internal static class Patch_KingFledCity
    {
        private static void Prefix(Kingdom pKingdom, Actor pActor)
        {
            EventHooks.Safe("logKingFledCity", () =>
                Chronicle.Record("king_fled", 2, "kingdom", EventHooks.Name(pKingdom), "king", EventHooks.Name(pActor), "city", pActor.city?.name));
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logRoyalClanChanged))]
    internal static class Patch_RoyalClanChanged
    {
        private static void Prefix(Kingdom pKingdom, Clan pOldClan, Clan pNewClan)
        {
            EventHooks.Safe("logRoyalClanChanged", () =>
                Chronicle.Record("royal_clan_coup", 3, "kingdom", EventHooks.Name(pKingdom), "old_clan", pOldClan?.name, "new_clan", pNewClan?.name, "king", EventHooks.Name(pKingdom.king)));
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logRoyalClanNoMore))]
    internal static class Patch_RoyalClanNoMore
    {
        private static void Prefix(Kingdom pKingdom, Clan pClan)
        {
            EventHooks.Safe("logRoyalClanNoMore", () =>
                Chronicle.Record("royal_clan_extinct", 2, "kingdom", EventHooks.Name(pKingdom), "clan", pClan?.name));
        }
    }

    // ---------------- cities ----------------

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logNewCity))]
    internal static class Patch_NewCity
    {
        private static void Prefix(City pCity)
        {
            if (!Gazette.Settings.record_new_cities)
            {
                return;
            }
            EventHooks.Safe("logNewCity", () =>
                Chronicle.Record("city_new", 1, "city", pCity.name, "kingdom", EventHooks.Name(pCity.kingdom)));
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logCityRevolt))]
    internal static class Patch_CityRevolt
    {
        private static void Prefix(City pCity)
        {
            EventHooks.Safe("logCityRevolt", () =>
                Chronicle.Record("city_revolt", 3, "city", pCity.name, "kingdom", EventHooks.Name(pCity.kingdom), "leader", EventHooks.Name(pCity.leader)));
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logCityDestroyed))]
    internal static class Patch_CityDestroyed
    {
        private static void Prefix(City pCity)
        {
            EventHooks.Safe("logCityDestroyed", () =>
                Chronicle.Record("city_destroyed", 2, "city", pCity.name, "kingdom", EventHooks.Name(pCity.kingdom)));
        }
    }

    // ---------------- wars and alliances ----------------

    [HarmonyPatch(typeof(WarManager), nameof(WarManager.newWar))]
    internal static class Patch_NewWar
    {
        private static void Postfix(War __result, Kingdom pAttacker, Kingdom pDefender, WarTypeAsset pType)
        {
            if (__result == null || (pType != null && pType.total_war))
            {
                return;
            }
            EventHooks.Safe("newWar", () =>
                Chronicle.Record("war_started", 3,
                    "war", __result.name,
                    "attacker", EventHooks.Name(pAttacker),
                    "defender", EventHooks.Name(pDefender),
                    "attacker_king", EventHooks.Name(pAttacker?.king),
                    "defender_king", EventHooks.Name(pDefender?.king),
                    "war_type", EventHooks.Pretty(pType?.id)));
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logNewTotalWar))]
    internal static class Patch_TotalWar
    {
        private static void Prefix(Kingdom pKingdom)
        {
            EventHooks.Safe("logNewTotalWar", () =>
                Chronicle.Record("war_total", 4, "kingdom", EventHooks.Name(pKingdom), "king", EventHooks.Name(pKingdom.king)));
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logWarEnded))]
    internal static class Patch_WarEnded
    {
        private static void Prefix(War pWar)
        {
            EventHooks.Safe("logWarEnded", () =>
            {
                WarWinner winner = pWar.data.winner;
                string attackers = EventHooks.JoinNames(pWar.getAllAttackers());
                string defenders = EventHooks.JoinNames(pWar.getAllDefenders());
                string winnerNames = winner == WarWinner.Attackers ? attackers : winner == WarWinner.Defenders ? defenders : "";
                string loserNames = winner == WarWinner.Attackers ? defenders : winner == WarWinner.Defenders ? attackers : "";
                Chronicle.Record("war_ended", 3,
                    "war", pWar.name,
                    "attackers", attackers,
                    "defenders", defenders,
                    "outcome", winner.ToString().ToLowerInvariant(),
                    "winner", winnerNames,
                    "loser", loserNames,
                    "dead_attackers", pWar.getDeadAttackers().ToString(),
                    "dead_defenders", pWar.getDeadDefenders().ToString(),
                    "years", EventHooks.Years(pWar.data.created_time));
            });
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logAllianceCreated))]
    internal static class Patch_AllianceCreated
    {
        private static void Prefix(Alliance pAlliance)
        {
            EventHooks.Safe("logAllianceCreated", () =>
                Chronicle.Record("alliance_new", 2, "alliance", pAlliance.name, "members", EventHooks.JoinNames(pAlliance.kingdoms_list)));
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logAllianceDisolved))]
    internal static class Patch_AllianceDissolved
    {
        private static void Prefix(Alliance pAlliance)
        {
            EventHooks.Safe("logAllianceDisolved", () =>
                Chronicle.Record("alliance_broken", 3, "alliance", pAlliance.name, "members", EventHooks.JoinNames(pAlliance.kingdoms_list), "age", EventHooks.Years(pAlliance.data.created_time)));
        }
    }

    // ---------------- disasters ----------------

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logDisaster))]
    internal static class Patch_Disaster
    {
        private static void Prefix(DisasterAsset pAsset, string pName, City pCity, Actor pUnit)
        {
            EventHooks.Safe("logDisaster", () =>
            {
                if (pAsset == null || string.IsNullOrEmpty(pAsset.world_log))
                {
                    return;
                }
                Chronicle.Record("disaster", 3,
                    "disaster", pAsset.id,
                    "disaster_name", EventHooks.Pretty(pAsset.id),
                    "name", pName,
                    "city", pCity?.name,
                    "kingdom", EventHooks.Name(pCity?.kingdom),
                    "unit", EventHooks.Name(pUnit));
            });
        }
    }

    // ---------------- creatures ----------------

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logFavDead))]
    internal static class Patch_FavDead
    {
        private static void Prefix(Actor pActor)
        {
            EventHooks.Safe("logFavDead", () =>
                Chronicle.Record("favorite_dead", 2, "unit", EventHooks.Name(pActor), "species", EventHooks.Species(pActor?.asset), "age", pActor?.getAge().ToString(), "kingdom", pActor?.kingdom != null && pActor.kingdom.isCiv() ? pActor.kingdom.name : ""));
        }
    }

    [HarmonyPatch(typeof(WorldLog), nameof(WorldLog.logFavMurder))]
    internal static class Patch_FavMurder
    {
        private static void Prefix(Actor pActor, Actor pAttacker)
        {
            EventHooks.Safe("logFavMurder", () =>
                Chronicle.Record("favorite_killed", 3, "unit", EventHooks.Name(pActor), "species", EventHooks.Species(pActor?.asset), "killer", EventHooks.Name(pAttacker), "killer_species", EventHooks.Species(pAttacker?.asset)));
        }
    }

    [HarmonyPatch(typeof(Actor), nameof(Actor.newKillAction))]
    internal static class Patch_KillMilestone
    {
        private static void Postfix(Actor __instance, Actor pDeadUnit)
        {
            EventHooks.Safe("newKillAction", () =>
            {
                if (__instance == null || !__instance.isAlive())
                {
                    return;
                }
                int kills = __instance.data.kills;
                int[] milestones = Gazette.Settings.kill_milestones;
                if (milestones == null || Array.IndexOf(milestones, kills) < 0)
                {
                    return;
                }
                long id = __instance.getID();
                if (Chronicle.Data.kill_milestones.TryGetValue(id, out int reported) && reported >= kills)
                {
                    return;
                }
                Chronicle.Data.kill_milestones[id] = kills;
                int importance = kills >= 100 ? 3 : 2;
                Chronicle.Record("creature_milestone", importance,
                    "unit", EventHooks.Name(__instance),
                    "species", EventHooks.Species(__instance.asset),
                    "kills", kills.ToString(),
                    "kingdom", __instance.kingdom != null && __instance.kingdom.isCiv() ? __instance.kingdom.name : "",
                    "last_victim", EventHooks.Name(pDeadUnit),
                    "last_victim_species", EventHooks.Species(pDeadUnit?.asset),
                    "is_king", __instance.isKing() ? "yes" : "");
            });
        }
    }

    // ---------------- world save / load ----------------

    [HarmonyPatch(typeof(MapBox), nameof(MapBox.addClearWorld))]
    internal static class Patch_ClearWorld
    {
        private static void Prefix()
        {
            EventHooks.Safe("addClearWorld", Chronicle.Reset);
        }
    }

    [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.loadData))]
    internal static class Patch_LoadWorld
    {
        private static void Postfix(string pPath)
        {
            EventHooks.Safe("loadData", () => Chronicle.LoadFrom(pPath));
        }
    }

    [HarmonyPatch(typeof(SaveManager), nameof(SaveManager.saveWorldToDirectory))]
    internal static class Patch_SaveWorld
    {
        private static void Postfix(string pFolder)
        {
            EventHooks.Safe("saveWorldToDirectory", () => Chronicle.SaveTo(SaveManager.folderPath(pFolder)));
        }
    }
}
