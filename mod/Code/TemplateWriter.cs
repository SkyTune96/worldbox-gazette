using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace WorldBoxGazette
{
    /// <summary>
    /// Writes gazette text from fixed templates. {key} is replaced by the event field of that name.
    /// A [[ ... ]] segment is dropped when any {key} inside it has no value, so optional facts read cleanly.
    /// Variants are picked from the event id, so the same event always reads the same way.
    /// </summary>
    public static class TemplateWriter
    {
        private class Template
        {
            public string[] headlines;
            public string[] bodies;
            public string brief;
        }

        private static readonly Regex OptionalSegment = new Regex(@"\[\[(.*?)\]\]", RegexOptions.Singleline);
        private static readonly Regex Placeholder = new Regex(@"\{([a-z_]+)\}");

        private static Template T(string[] pHeadlines, string[] pBodies, string pBrief)
        {
            return new Template { headlines = pHeadlines, bodies = pBodies, brief = pBrief };
        }

        private static readonly Dictionary<string, Template> Templates = new Dictionary<string, Template>
        {
            ["kingdom_new"] = T(
                new[] { "A New Banner Rises: {kingdom} Founded", "{kingdom} Declares Itself a Kingdom", "Borders Drawn as {kingdom} Is Born" },
                new[]
                {
                    "The [[{species} ]]settlers [[of {capital} ]]have proclaimed the kingdom of {kingdom}[[, with {king} at its head]]. Neighbours are said to be watching the new borders closely.",
                    "Bells rang [[in {capital} ]]this year as {kingdom} raised its banner for the first time. [[Its first ruler, {king}, promised 'bread, walls and glory, in that order'.]]",
                    "Cartographers are out of ink again: {kingdom}, a [[{species} ]]realm, now claims a place on the map[[ from its seat at {capital}]]."
                },
                "{kingdom} founded[[ by the {species}]]."),

            ["kingdom_destroyed"] = T(
                new[] { "{kingdom} Is No More", "The Fall of {kingdom}", "{kingdom} Wiped From the Map" },
                new[]
                {
                    "After [[{age} years of ]]history, the [[{species} ]]kingdom of {kingdom} has fallen. Its last cities are lost and its banners torn down. Historians are already arguing over who to blame.",
                    "There is no {kingdom} any more. The realm[[, {age} years old,]] collapsed this year, and its survivors now answer to new masters, or to no one.",
                    "Mapmakers have struck {kingdom} from their charts. [[It lasted {age} years. ]]Few mourners could be found, mostly because few subjects could be found."
                },
                "{kingdom} has fallen[[ after {age} years]]."),

            ["kingdom_shattered"] = T(
                new[] { "Crown Shattered: {kingdom} Splits Apart", "No Heir, No Peace: {kingdom} Breaks Into Pieces" },
                new[]
                {
                    "With no clear heir to the throne, the lords of {kingdom} have gone their own ways. New realms have risen from the pieces, each claiming to be the true successor.",
                    "The crown of {kingdom} lies in pieces. Without a ruler to hold it together, its cities have split into rival states."
                },
                "{kingdom} shattered after a crisis of succession."),

            ["kingdom_fractured"] = T(
                new[] { "{kingdom} Fractures as Cities Break Away", "Cracks in the Realm: {kingdom} Splinters" },
                new[]
                {
                    "Rebellious cities have torn away from {kingdom}, leaving the realm smaller and angrier.",
                    "{kingdom} has fractured. Former subjects now fly their own flags and refuse to pay the old taxes."
                },
                "{kingdom} fractured as cities broke away."),

            ["king_new"] = T(
                new[] { "{king} Crowned in {kingdom}", "{kingdom} Has a Ruler: {king}" },
                new[]
                {
                    "{kingdom} has a new ruler: {king}[[, aged {king_age}]]. Courtiers describe the new monarch as 'very regal, probably'.",
                    "The crown of {kingdom} now rests on the head of {king}[[, {king_age} years old]]. The coronation feast reportedly ran out of pie within the hour."
                },
                "{king} crowned in {kingdom}."),

            ["king_succession"] = T(
                new[] { "The King Is Dead, Long Live {king}", "Crown Passes to {king} in {kingdom}" },
                new[]
                {
                    "The crown of {kingdom} has passed from {previous_king} to {king}[[, aged {king_age}]]. Whether the new ruler will outshine the old is the talk of every tavern.",
                    "{previous_king} is gone and {king} now rules {kingdom}. Loyalists of the old regime are keeping their opinions, and their heads, down."
                },
                "{king} succeeded {previous_king} in {kingdom}."),

            ["king_dead"] = T(
                new[] { "{kingdom} Mourns {king}", "King {king} Is Dead", "Black Banners Over {kingdom}" },
                new[]
                {
                    "King {king} of {kingdom} has died[[ at the age of {age}]][[ after a reign of {reign} years]]. The realm holds its breath as the question of succession looms.",
                    "{kingdom} is in mourning. {king}[[, who ruled for {reign} years,]] has passed away[[ aged {age}]]. Rival claimants are said to be polishing their crowns already."
                },
                "King {king} of {kingdom} died[[ aged {age}]]."),

            ["king_killed"] = T(
                new[] { "Regicide! {king} of {kingdom} Slain", "King {king} Cut Down", "Murder Most Royal in {kingdom}" },
                new[]
                {
                    "King {king} of {kingdom} was killed[[ by {killer}]][[ of {killer_kingdom}]][[, a {killer_species}]]. The court is in uproar and the guards are being asked some very pointed questions.",
                    "Shock in {kingdom}: its ruler {king} is dead, slain[[ by {killer}]][[ of {killer_kingdom}]]. Every throne in the world feels a little less comfortable tonight."
                },
                "King {king} of {kingdom} was slain[[ by {killer}]]."),

            ["king_assassinated"] = T(
                new[] { "Betrayal in {kingdom}: King {king} Murdered", "Stabbed in the Back! {king} Killed by Own Subject" },
                new[]
                {
                    "King {king} of {kingdom} has been murdered[[ by {killer}]], one of the crown's own subjects. The palace is sealed and nobody trusts anybody.",
                    "Treachery at court: {king} of {kingdom} fell not to a foreign blade but to a familiar one[[, wielded by {killer}]]."
                },
                "King {king} of {kingdom} was murdered by one of their own[[, {killer}]]."),

            ["king_left"] = T(
                new[] { "{king} Abandons the Throne of {kingdom}", "{kingdom} Left Without a Ruler" },
                new[]
                {
                    "{king} has walked away from the throne of {kingdom}. The court was left with an empty chair and a great many unsigned papers.",
                    "Ruler {king} has quit {kingdom}. Nobody is quite sure whether to call it an abdication or a very long holiday."
                },
                "{king} abandoned the throne of {kingdom}."),

            ["king_fled"] = T(
                new[] { "King {king} Flees[[ {city}]]", "Royal Retreat: {king} Runs for It" },
                new[]
                {
                    "{king} of {kingdom} has fled[[ {city}]] as danger closed in. Supporters call it a tactical withdrawal; everyone else calls it running away.",
                    "The ruler of {kingdom}, {king}, was seen leaving[[ {city}]] in a hurry, crown clutched to chest."
                },
                "{king} of {kingdom} fled[[ {city}]]."),

            ["royal_clan_coup"] = T(
                new[] { "Coup in {kingdom}: {new_clan} Seizes the Crown", "Palace Shake-up as {new_clan} Takes Power" },
                new[]
                {
                    "The {old_clan} clan has lost the throne of {kingdom} to the rival {new_clan} clan[[, now led by {king}]]. Former favourites are packing quietly.",
                    "Power changed hands in {kingdom} as the {new_clan} clan pushed the {old_clan} clan off the throne. Betrayal, say the losers. Destiny, say the winners."
                },
                "The {new_clan} clan seized the crown of {kingdom} from the {old_clan} clan."),

            ["royal_clan_extinct"] = T(
                new[] { "Royal Line of {clan} Dies Out" },
                new[] { "The {clan} clan, once rulers of {kingdom}, has no heirs left. The throne awaits a new family." },
                "The royal {clan} clan of {kingdom} died out."),

            ["city_new"] = T(
                new[] { "New City: {city}" },
                new[] { "Settlers have founded {city}[[ in {kingdom}]]." },
                "{city} founded[[ in {kingdom}]]."),

            ["city_revolt"] = T(
                new[] { "{city} Revolts Against {kingdom}", "Rebellion! {city} Breaks Free" },
                new[]
                {
                    "The people of {city} have risen against {kingdom}[[ under {leader}]] and declared independence. Loyalists call it treason; the rebels call it Tuesday.",
                    "{city} has turned its back on {kingdom}. [[Rebel leader {leader} told this paper: 'We are done paying for their wars.']]"
                },
                "{city} revolted against {kingdom}."),

            ["city_destroyed"] = T(
                new[] { "{city} Razed", "{city} Lost Forever" },
                new[] { "The city of {city}[[ in {kingdom}]] has been destroyed. Only ruins and rumours remain." },
                "{city}[[ in {kingdom}]] was destroyed."),

            ["war_started"] = T(
                new[] { "War! {attacker} Marches on {defender}", "{attacker} Declares War on {defender}", "Drums of War: {attacker} vs {defender}" },
                new[]
                {
                    "[[Under {attacker_king}, ]]{attacker} has declared war on {defender}. [[Scribes are already calling it {war}. ]][[{defender_king} has vowed to defend every field and fence.]]",
                    "Peace is over. {attacker} has sent its armies against {defender}[[ in what is being called {war}]]. Blacksmiths on both sides report record sales."
                },
                "{attacker} declared war on {defender}[[ ({war})]]."),

            ["war_total"] = T(
                new[] { "Total War: {kingdom} Declares War on the World", "{kingdom} Against Everyone" },
                new[] { "{kingdom}[[, led by {king},]] has declared war on every other realm. Ambassadors are being sent home in a hurry." },
                "{kingdom} declared total war."),

            ["war_ended_victory"] = T(
                new[] { "Victory for {winner} as {war} Ends", "{war} Is Over: {winner} Triumphant", "{loser} Defeated" },
                new[]
                {
                    "{war} is over, and {winner} stands victorious over {loser}. [[The attackers lost {dead_attackers} and the defenders {dead_defenders}. ]][[The fighting lasted {years} years.]]",
                    "Bells of victory ring for {winner}, while {loser} counts the cost. [[After {years} years, ]]{war} has come to an end."
                },
                "{war} ended in victory for {winner}."),

            ["war_ended_peace"] = T(
                new[] { "Peace at Last: {war} Is Over", "{war} Ends With No Winner" },
                new[]
                {
                    "After [[{years} years of ]]fighting between {attackers} and {defenders}, {war} has ended with no clear winner. [[Losses stand at {dead_attackers} attackers and {dead_defenders} defenders.]]",
                    "The guns, or rather the catapults, have fallen silent: {war} between {attackers} and {defenders} is over. Both sides claim they were winning."
                },
                "{war} ended without a victor."),

            ["alliance_new"] = T(
                new[] { "{alliance} Formed", "New Pact: The {alliance}" },
                new[]
                {
                    "[[{members} ]]have signed a pact and formed the {alliance}. Rivals are taking notes.",
                    "A handshake heard around the world: the {alliance} unites[[ {members}]]."
                },
                "The {alliance} was formed[[ by {members}]]."),

            ["alliance_broken"] = T(
                new[] { "{alliance} Collapses", "Friends No More: {alliance} Dissolved" },
                new[]
                {
                    "Old friends no more: the {alliance}[[, which joined {members},]] has dissolved[[ after {age} years]]. Whispers of betrayal fill the taverns.",
                    "The {alliance} is finished. Diplomats deny any bad blood, while quietly moving their troops."
                },
                "The {alliance} was dissolved."),

            ["disaster"] = T(
                new[] { "Disaster: {disaster_name}[[ Strikes {city}]]", "Catastrophe! {disaster_name} Reported[[ Near {city}]]" },
                new[]
                {
                    "Witnesses report a {disaster_name}[[ near {city}]][[ in {kingdom}]]. {flavor}",
                    "Calamity struck this year in the form of a {disaster_name}[[, close to {city}]]. {flavor}"
                },
                "{disaster_name}[[ near {city}]]."),

            ["favorite_dead"] = T(
                new[] { "Beloved {unit} Dies", "Farewell, {unit}" },
                new[] { "{unit} the {species}, a favourite of the gods, has died[[ at the age of {age}]][[ in {kingdom}]]. Flowers are piling up at the old haunts." },
                "{unit} the {species} died[[ aged {age}]]."),

            ["favorite_killed"] = T(
                new[] { "{unit} Slain[[ by {killer}]]", "Tragedy: Favourite {unit} Killed" },
                new[] { "{unit} the {species}, a favourite of the gods, was killed[[ by {killer}]][[ the {killer_species}]]. The heavens are said to be displeased." },
                "{unit} the {species} was killed[[ by {killer}]]."),

            ["creature_milestone"] = T(
                new[] { "{unit} the {species} Claims {kills} Kills", "Body Count Rising: {unit} Reaches {kills}", "Who Will Stop {unit}?" },
                new[]
                {
                    "{unit}, a [[{kingdom} ]]{species}, has now killed {kills} creatures[[; the latest was {last_victim} the {last_victim_species}]]. Parents warn their children to stay indoors.",
                    "The tally of {unit} the {species} has hit {kills}. [[Victim number {kills} was {last_victim}. ]]Bards are already writing songs, mostly to stay on the right side of this one."
                },
                "{unit} the {species} reached {kills} kills."),

            ["plague_outbreak"] = T(
                new[] { "Plague! Sickness Spreads[[ in {kingdom}]]", "Outbreak: {infected} Struck by Plague" },
                new[]
                {
                    "Physicians report {infected} cases of plague[[, most of them in {kingdom}]]. Citizens are urged to avoid coughing strangers and suspicious rats.",
                    "A plague has broken out[[ in {kingdom}]]. {infected} creatures already carry it, and the herbalists have run out of garlic."
                },
                "Plague broke out with {infected} infected[[, mostly in {kingdom}]]."),

            ["plague_spreading"] = T(
                new[] { "Plague Spreads: {infected} Now Infected", "Epidemic Grows[[ in {kingdom}]]" },
                new[] { "The plague is spreading fast: {infected} creatures are now sick[[ and {deaths} have died]][[. {kingdom} is the worst hit]]." },
                "Plague now infects {infected}."),

            ["plague_ended"] = T(
                new[] { "The Plague Is Over", "Sickness Retreats at Last" },
                new[] { "The epidemic has burned itself out. At its peak {peak} creatures were infected[[, and {deaths} died]][[ over {years} years]]. Survivors celebrate with cautious hugs." },
                "The plague ended[[ after {deaths} deaths]].")
        };

        private static readonly Dictionary<string, string> DisasterFlavor = new Dictionary<string, string>
        {
            ["tornado"] = "Roofs, sheep and at least one surprised farmer were last seen heading skyward.",
            ["meteor"] = "Astronomers insist they saw it coming. Nobody believes them.",
            ["earthquake"] = "The ground shook, walls cracked, and several cellars are now considerably deeper.",
            ["hellspawn"] = "Demons poured from the earth. Clergy say they warned everyone about this.",
            ["ice"] = "Frost-covered invaders marched out of the cold. Blankets are selling out.",
            ["alien"] = "Strange flying machines were sighted. Officials are asking residents not to accept any rides.",
            ["dragon"] = "A dragon from the far lands was spotted. Insurance claims for 'scorching' have tripled.",
            ["bandit"] = "Bandits are raiding the roads. Travellers are advised to carry less gold and more swords.",
            ["mage"] = "An evil mage has appeared, and is reported to be extremely evil.",
            ["necromancer"] = "The dead are walking again. Gravediggers are demanding overtime.",
            ["snowman"] = "Snowmen have appeared out of nowhere, and they do not look friendly.",
            ["garden"] = "Plants have started behaving very strangely. Gardeners are keeping their distance.",
            ["greg"] = "Abominations walk the land. Witnesses describe them as 'very Greg'.",
            ["biomass"] = "A creeping biomass is spreading. Do not touch it. Do not feed it.",
            ["tumor"] = "A pulsing tumor has taken root in the land. Locals describe the smell as 'memorable'.",
            ["heat"] = "A heatwave is scorching the land. Ice merchants are the new nobility.",
            ["mad"] = "A wave of madness has gripped the minds of the people. Everyone is looking at everyone else funny."
        };

        public static GazetteEdition WriteEdition(List<GazetteEvent> pEvents, GazetteConfig pSettings)
        {
            GazetteEdition edition = new GazetteEdition();
            List<GazetteEvent> ordered = pEvents.OrderByDescending(e => e.importance).ThenBy(e => e.time).ToList();

            List<GazetteEvent> full = ordered.Where(e => e.importance >= pSettings.article_min_importance).Take(System.Math.Max(1, pSettings.max_articles_per_edition)).ToList();
            if (full.Count == 0 && ordered.Count > 0)
            {
                full.Add(ordered[0]);
            }
            foreach (GazetteEvent ev in full)
            {
                edition.articles.Add(new GazetteArticle
                {
                    event_ids = new List<int> { ev.id },
                    headline = Headline(ev),
                    body = Body(ev)
                });
            }

            List<GazetteEvent> briefs = ordered.Where(e => !full.Contains(e)).OrderBy(e => e.time).ToList();
            List<GazetteEvent> newCities = briefs.Where(e => e.type == "city_new").ToList();
            foreach (GazetteEvent ev in briefs.Where(e => e.type != "city_new").Take(25))
            {
                edition.articles.Add(new GazetteArticle { event_ids = new List<int> { ev.id }, body = "Year " + ev.year + ": " + Brief(ev), brief = true });
            }
            int dropped = System.Math.Max(0, briefs.Count(e => e.type != "city_new") - 25);
            if (newCities.Count > 0)
            {
                List<string> names = newCities.Select(e => e.Get("city")).Where(n => n.Length > 0).Distinct().ToList();
                string list = names.Count <= 6 ? string.Join(", ", names) : string.Join(", ", names.Take(6)) + " and " + (names.Count - 6) + " more";
                edition.articles.Add(new GazetteArticle
                {
                    event_ids = newCities.Select(e => e.id).ToList(),
                    body = (newCities.Count == 1 ? "New settlement: " : newCities.Count + " new settlements: ") + list + ".",
                    brief = true
                });
            }
            if (dropped > 0)
            {
                edition.articles.Add(new GazetteArticle { body = "...and " + dropped + " smaller happenings our reporters could not fit on the page.", brief = true });
            }
            return edition;
        }

        private static Template Find(GazetteEvent pEvent)
        {
            string key = pEvent.type;
            if (key == "war_ended")
            {
                key = pEvent.Get("winner").Length > 0 ? "war_ended_victory" : "war_ended_peace";
            }
            Templates.TryGetValue(key, out Template template);
            return template;
        }

        public static string Headline(GazetteEvent pEvent)
        {
            Template template = Find(pEvent);
            if (template == null)
            {
                return EventHooks.Pretty(pEvent.type);
            }
            return Fill(Pick(template.headlines, pEvent.id), pEvent);
        }

        public static string Body(GazetteEvent pEvent)
        {
            Template template = Find(pEvent);
            if (template == null)
            {
                return string.Join("; ", pEvent.fields.Select(kv => kv.Key + ": " + kv.Value)) + ".";
            }
            return Fill(Pick(template.bodies, pEvent.id * 7 + 3), pEvent);
        }

        public static string Brief(GazetteEvent pEvent)
        {
            Template template = Find(pEvent);
            return template == null ? Headline(pEvent) + "." : Fill(template.brief, pEvent);
        }

        private static string Pick(string[] pOptions, int pSeed)
        {
            if (pOptions == null || pOptions.Length == 0)
            {
                return "";
            }
            uint hash = unchecked((uint)pSeed * 2654435761u);
            return pOptions[(int)(hash % (uint)pOptions.Length)];
        }

        private static string Fill(string pTemplate, GazetteEvent pEvent)
        {
            if (string.IsNullOrEmpty(pTemplate))
            {
                return "";
            }
            string text = OptionalSegment.Replace(pTemplate, m =>
            {
                string inner = m.Groups[1].Value;
                foreach (Match ph in Placeholder.Matches(inner))
                {
                    if (Value(pEvent, ph.Groups[1].Value).Length == 0)
                    {
                        return "";
                    }
                }
                return inner;
            });
            text = Placeholder.Replace(text, m =>
            {
                string value = Value(pEvent, m.Groups[1].Value);
                return value.Length > 0 ? value : "someone";
            });
            text = Regex.Replace(text, @" {2,}", " ").Replace(" .", ".").Replace(" ,", ",").Trim();
            return text;
        }

        private static string Value(GazetteEvent pEvent, string pKey)
        {
            if (pKey == "year")
            {
                return pEvent.year.ToString();
            }
            if (pKey == "flavor")
            {
                string id = pEvent.Get("disaster");
                foreach (KeyValuePair<string, string> kv in DisasterFlavor)
                {
                    if (id.Contains(kv.Key))
                    {
                        return kv.Value;
                    }
                }
                return "The authorities ask everyone to remain calm, from a safe distance.";
            }
            if (pKey == "age" || pKey == "reign" || pKey == "years")
            {
                // "0 years" reads badly; treat it as unknown.
                string v = pEvent.Get(pKey);
                return v == "0" ? "" : v;
            }
            return pEvent.Get(pKey);
        }
    }
}
