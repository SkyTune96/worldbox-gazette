using System;
using System.IO;
using System.Linq;
using HarmonyLib;
using NeoModLoader.api;
using NeoModLoader.General;
using NeoModLoader.services;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace WorldBoxGazette
{
    /// <summary>Shared state and logging for the mod.</summary>
    public static class Gazette
    {
        public static GazetteConfig Settings = new GazetteConfig();
        public static LlmWriter Llm;
        public static GazettePanel Panel;
        public static bool Debug;

        public static void LogInfo(string pMessage)
        {
            LogService.LogInfo("[Gazette] " + pMessage);
        }

        public static void LogWarning(string pMessage)
        {
            LogService.LogWarning("[Gazette] " + pMessage);
        }

        public static void LogDebug(string pMessage)
        {
            if (Debug)
            {
                LogService.LogInfo("[Gazette] " + pMessage);
            }
        }

        public static void RequestLlmRewrite(GazetteEdition pEdition)
        {
            if (pEdition == null || Llm == null)
            {
                return;
            }
            if (!Settings.llm.enabled)
            {
                LogInfo("LLM rewrite requested but llm.enabled is false in " + Settings.LoadedFrom + "; trying anyway for this edition");
            }
            Llm.Enqueue(pEdition);
        }
    }

    public class GazetteMod : BasicMod<GazetteMod>
    {
        public const string HARMONY_ID = "skytune96.worldbox.gazette";

        private KeyCode _hotkey = KeyCode.J;

        protected override void OnModLoad()
        {
            string folder = GetDeclaration().FolderPath;
            Gazette.Settings = GazetteConfig.Load(folder);
            Gazette.Debug = File.Exists(Path.Combine(folder, "debug.txt"));
            if (!Enum.TryParse(Gazette.Settings.hotkey, true, out _hotkey))
            {
                _hotkey = KeyCode.J;
            }

            Harmony harmony = new Harmony(HARMONY_ID);
            EventHooks.Apply(harmony);
            Gazette.LogInfo("Patched " + harmony.GetPatchedMethods().Count() + " game methods");

            Gazette.Llm = new LlmWriter(this);
            Chronicle.EditionPrinted += edition =>
            {
                if (Gazette.Settings.llm.enabled)
                {
                    Gazette.Llm.Enqueue(edition);
                }
            };

            Gazette.Panel = GazettePanel.Create(transform);
            AddToolbarButton(folder);

            Gazette.LogInfo("WorldBox Gazette " + GetDeclaration().Version + " ready. Press " + _hotkey + " to read. LLM mode " + (Gazette.Settings.llm.enabled ? "on (" + Gazette.Settings.llm.endpoint + ")" : "off"));
        }

        private void AddToolbarButton(string pFolder)
        {
            try
            {
                Sprite icon = LoadSprite(Path.Combine(pFolder, "icon.png"));
                LM.AddToCurrentLocale("gazette_open", "The WorldBox Gazette");
                LM.AddToCurrentLocale("gazette_open Description", "Read the world's newspaper. Hotkey: " + _hotkey);
                PowerButton button = PowerButtonCreator.CreateSimpleButton("gazette_open", () => Gazette.Panel.Toggle(), icon);
                PowerButtonCreator.AddButtonToTab(button, PowerButtonCreator.GetTab(PowerTabNames.Main));
            }
            catch (Exception e)
            {
                Gazette.LogWarning("Could not add the toolbar button (the hotkey still works): " + e.Message);
            }
        }

        private static Sprite LoadSprite(string pPath)
        {
            Texture2D texture = new Texture2D(2, 2) { filterMode = FilterMode.Point };
            if (File.Exists(pPath))
            {
                texture.LoadImage(File.ReadAllBytes(pPath));
            }
            return Sprite.Create(texture, new Rect(0, 0, texture.width, texture.height), new Vector2(0.5f, 0.5f), 1f);
        }

        private void Update()
        {
            try
            {
                PlagueWatcher.Tick(Time.unscaledDeltaTime);
                Chronicle.CheckEditionDue();
                HandleKeys();
            }
            catch (Exception e)
            {
                Gazette.LogWarning("Update failed: " + e);
            }
        }

        private void HandleKeys()
        {
            if (Gazette.Panel == null)
            {
                return;
            }
            if (Gazette.Panel.IsOpen && Input.GetKeyDown(KeyCode.Escape))
            {
                Gazette.Panel.Hide();
                return;
            }
            if (!Input.GetKeyDown(_hotkey) || IsTyping())
            {
                return;
            }
            Gazette.Panel.Toggle();
        }

        private static bool IsTyping()
        {
            GameObject selected = EventSystem.current != null ? EventSystem.current.currentSelectedGameObject : null;
            return selected != null && selected.GetComponent<InputField>() != null;
        }
    }
}
