# WorldBox Gazette

A WorldBox mod (NeoModLoader) that records notable world events into a per-world chronicle and prints them as
an in-game newspaper. Articles are written from templates; an optional mode sends each new edition to a local
LLM (any OpenAI-compatible chat endpoint) for tabloid-style rewriting, falling back to the template text when
the endpoint can't be reached.

Built and tested against WorldBox 0.51.2 (build 719) and NeoModLoader commit `0d87dc75`.

| Template edition | Rewritten by a local LLM |
|---|---|
| ![Template edition](docs/template-edition.png) | ![LLM edition](docs/llm-edition.png) |

(The template screenshot predates a layout fix that gives the articles the space the buttons take there.)

## Install

1. **NeoModLoader**: subscribe on the Steam Workshop (item 3080294469), then copy
   `steamapps/workshop/content/1206560/3080294469/NeoModLoader.dll` (and `.pdb`) into
   `worldbox/worldbox_Data/StreamingAssets/mods/`. The game itself only loads DLLs from that folder.
   A copy there does not auto-update: re-copy it after Steam updates the Workshop item.
2. **Experimental mode**: in game, Settings > Other Settings > Experimental Mode = ON. The game's mod loader only
   runs with it on, and the game switches it off again after every game update (re-enable it then).
3. **This mod**: run `scripts/deploy.ps1`. It copies `mod/` to `worldbox/Mods/WorldBoxGazette/`.
   NML compiles `Code/*.cs` itself on game start. An existing `gazette_config.json` there is kept.

Note: once NML is installed it also loads every Workshop mod you are subscribed to. Disable the ones you don't
want in NML's mod list (the NML button in the game's main tab).

## Use

- Press **J** (configurable) or the newspaper button in the main power tab to open the Gazette. Esc closes it.
- **< Older / Newer >** page through editions. **Print now** prints waiting stories immediately.
  **LLM rewrite** sends the edition shown to the LLM, even when automatic LLM mode is off.
- An edition prints every `edition_every_years` in-game years when something happened, or early once
  `print_early_after_major_events` major stories are waiting.

## What gets recorded

| Source | Events |
|---|---|
| `WorldLog` prefixes (the game's own history feed) | kingdom founded / destroyed / shattered / fractured; king crowned, succession, died, killed, assassinated by own subject, fled, abdicated; royal clan coup / extinct; city founded / revolt / destroyed; total war; war ended (winner, losses, length); alliance formed / dissolved; world disasters; favourite unit died / killed |
| `WarManager.newWar` postfix | war declared (war name, attacker, defender, kings, war type) |
| `Actor.newKillAction` postfix | creature kill milestones (10, 25, 50, 100...) |
| `PlagueWatcher` (polls every 4 s) | plague outbreak, rapid spread, end of epidemic (peak, deaths) |

## Saved with the world

The chronicle is written as `gazette_chronicle.json` next to `map.wbox` whenever the game saves a world
(slots and autosaves), and read back when that world is loaded. Generating or clearing a world starts a fresh
chronicle. Quitting without saving loses the chronicle along with the world.

## Config (`worldbox/Mods/WorldBoxGazette/gazette_config.json`)

Created with defaults on first run. Main keys:

| Key | Default | Meaning |
|---|---|---|
| `hotkey` | `J` | Unity `KeyCode` name |
| `edition_every_years` | 5 | Years between editions |
| `article_min_importance` | 3 | Importance (1-4) needed for a full article; lower goes to "In Brief" |
| `max_articles_per_edition` | 6 | |
| `record_new_cities` | true | New cities as grouped briefs |
| `kill_milestones` | 10, 25, 50, 100, 250, 500, 1000 | |
| `plague_outbreak_threshold` | 8 | Infected count that counts as an outbreak |
| `llm.enabled` | false | Send every new edition to the LLM |
| `llm.endpoint` | `http://127.0.0.1:8080/v1/chat/completions` | Any OpenAI-compatible chat completions URL |
| `llm.model` | `qwen3.6-35b-a3b-abliterated` | Model id; for the llama.cpp router this picks the preset |
| `llm.json_mode` | true | Sends `response_format: json_object` |
| `llm.disable_thinking` | true | Sends `/no_think` and `chat_template_kwargs.enable_thinking=false` (Qwen3-style models) |
| `llm.timeout_seconds` | 120 | |
| `llm.style` | tabloid | Free text inserted into the system prompt |

Restart the game after editing. For Ollama use `http://127.0.0.1:11434/v1/chat/completions` and an Ollama model
name. Put a file named `debug.txt` in the mod folder to log every recorded event to `Player.log`.

## How the LLM mode works

Editions are always printed with template text first. When LLM mode is on, the full articles (not the briefs)
are sent as one request: the event facts as JSON plus the template headline, asking for
`{"articles":[{"id","headline","body"}]}`. Matching articles get the new text; the edition line says
"rewritten by the tabloid desk". If the endpoint is unreachable, times out or replies with something unusable,
the template text stays and the edition line says "tabloid desk unavailable" (details in `Player.log`).

## Develop

- `dotnet build` compiles `mod/Code` against the game's assemblies and NML's publicized `Assembly-CSharp`
  (NML must have run once). This is only a compile check; NML compiles the shipped source in game.
- `tools/make_icon.py` redraws `mod/icon.png` (needs Pillow).
- Logs: `%USERPROFILE%/AppData/LocalLow/mkarpenko/WorldBox/Player.log`, lines start with `[NML]: [Gazette]`.

## License

MIT, see [LICENSE](LICENSE). WorldBox and NeoModLoader belong to their respective authors and are not included.
