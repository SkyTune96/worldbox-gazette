using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace WorldBoxGazette
{
    /// <summary>The newspaper window: its own overlay canvas built in code, so it does not depend on game prefabs.</summary>
    public class GazettePanel : MonoBehaviour
    {
        private static readonly Color Paper = new Color(0.95f, 0.91f, 0.81f, 0.98f);
        private static readonly Color Ink = new Color(0.13f, 0.10f, 0.07f, 1f);
        private static readonly Color FadedInk = new Color(0.35f, 0.29f, 0.22f, 1f);
        private static readonly Color Accent = new Color(0.55f, 0.13f, 0.10f, 1f);
        private static readonly Color ButtonColor = new Color(0.30f, 0.22f, 0.14f, 1f);

        private Font _font;
        private GameObject _root;
        private Text _metaLine;
        private Text _editionLine;
        private RectTransform _content;
        private ScrollRect _scroll;
        private Text _llmButtonLabel;

        /// <summary>Index into the editions list, or -1 for the newest edition.</summary>
        private int _index = -1;
        private int _drawnRevision = -1;
        private int _drawnIndex = -2;

        public bool IsOpen => _root != null && _root.activeSelf;

        public static GazettePanel Create(Transform pParent)
        {
            GameObject go = new GameObject("WorldBoxGazetteCanvas");
            go.transform.SetParent(pParent, false);
            Canvas canvas = go.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 400;
            CanvasScaler scaler = go.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.matchWidthOrHeight = 1f;
            go.AddComponent<GraphicRaycaster>();
            GazettePanel panel = go.AddComponent<GazettePanel>();
            panel.Build();
            panel.Hide();
            return panel;
        }

        public void Toggle()
        {
            if (IsOpen)
            {
                Hide();
            }
            else
            {
                Show();
            }
        }

        public void Show()
        {
            _index = -1;
            _drawnRevision = -1;
            _root.SetActive(true);
            Redraw();
        }

        public void Hide()
        {
            _root.SetActive(false);
        }

        private void Update()
        {
            if (!IsOpen)
            {
                return;
            }
            if (_drawnRevision != Chronicle.Revision || _drawnIndex != _index)
            {
                Redraw();
            }
        }

        // ---------------- building ----------------

        private void Build()
        {
            _font = PickFont();

            _root = new GameObject("Paper", typeof(RectTransform), typeof(Image));
            _root.transform.SetParent(transform, false);
            RectTransform rootRect = (RectTransform)_root.transform;
            rootRect.anchorMin = rootRect.anchorMax = new Vector2(0.5f, 0.5f);
            rootRect.sizeDelta = new Vector2(860f, 940f);
            _root.GetComponent<Image>().color = Paper;
            Outline outline = _root.AddComponent<Outline>();
            outline.effectColor = new Color(0.22f, 0.15f, 0.08f, 1f);
            outline.effectDistance = new Vector2(5f, -5f);

            VerticalLayoutGroup layout = _root.AddComponent<VerticalLayoutGroup>();
            layout.padding = new RectOffset(30, 30, 18, 18);
            layout.spacing = 4f;
            layout.childControlWidth = true;
            layout.childControlHeight = true;
            layout.childForceExpandWidth = true;
            layout.childForceExpandHeight = false;

            _metaLine = AddText(_root.transform, "", 15, FontStyle.Italic, TextAnchor.MiddleCenter, FadedInk);
            AddText(_root.transform, "The WorldBox Gazette", 54, FontStyle.Bold, TextAnchor.MiddleCenter, Ink);
            AddText(_root.transform, "All the news the gods see fit to print", 17, FontStyle.Italic, TextAnchor.MiddleCenter, FadedInk);
            AddRule(_root.transform, 4f, Ink);
            _editionLine = AddText(_root.transform, "", 16, FontStyle.Normal, TextAnchor.MiddleCenter, Ink);
            AddRule(_root.transform, 1.5f, Ink);

            BuildScrollArea(_root.transform);

            AddRule(_root.transform, 1.5f, Ink);
            BuildButtons(_root.transform);
        }

        private Font PickFont()
        {
            try
            {
                Font font = LocalizedTextManager.current_font;
                if (font != null)
                {
                    return font;
                }
            }
            catch
            {
                // game font not ready; use Unity's built-in one
            }
            return Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        }

        private void BuildScrollArea(Transform pParent)
        {
            GameObject scrollGo = new GameObject("Scroll", typeof(RectTransform), typeof(Image), typeof(ScrollRect), typeof(LayoutElement));
            scrollGo.transform.SetParent(pParent, false);
            scrollGo.GetComponent<Image>().color = new Color(0f, 0f, 0f, 0.025f);
            LayoutElement le = scrollGo.GetComponent<LayoutElement>();
            le.flexibleHeight = 1f;
            le.minHeight = 200f;

            GameObject viewport = new GameObject("Viewport", typeof(RectTransform), typeof(RectMask2D));
            viewport.transform.SetParent(scrollGo.transform, false);
            RectTransform vpRect = (RectTransform)viewport.transform;
            vpRect.anchorMin = Vector2.zero;
            vpRect.anchorMax = Vector2.one;
            vpRect.offsetMin = Vector2.zero;
            vpRect.offsetMax = Vector2.zero;

            GameObject content = new GameObject("Content", typeof(RectTransform), typeof(VerticalLayoutGroup), typeof(ContentSizeFitter));
            content.transform.SetParent(viewport.transform, false);
            _content = (RectTransform)content.transform;
            _content.anchorMin = new Vector2(0f, 1f);
            _content.anchorMax = new Vector2(1f, 1f);
            _content.pivot = new Vector2(0.5f, 1f);
            _content.offsetMin = Vector2.zero;
            _content.offsetMax = Vector2.zero;
            VerticalLayoutGroup vlg = content.GetComponent<VerticalLayoutGroup>();
            vlg.padding = new RectOffset(10, 14, 10, 16);
            vlg.spacing = 8f;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            content.GetComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            _scroll = scrollGo.GetComponent<ScrollRect>();
            _scroll.viewport = vpRect;
            _scroll.content = _content;
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Clamped;
            _scroll.scrollSensitivity = 40f;
        }

        private void BuildButtons(Transform pParent)
        {
            GameObject row = new GameObject("Buttons", typeof(RectTransform), typeof(HorizontalLayoutGroup), typeof(LayoutElement));
            row.transform.SetParent(pParent, false);
            LayoutElement rowLayout = row.GetComponent<LayoutElement>();
            rowLayout.preferredHeight = 42f;
            rowLayout.minHeight = 42f;
            // A force-expanding layout group reports flexible height 1; pin it so the articles get the space.
            rowLayout.flexibleHeight = 0f;
            HorizontalLayoutGroup hlg = row.GetComponent<HorizontalLayoutGroup>();
            hlg.spacing = 8f;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = true;
            hlg.childForceExpandHeight = true;

            AddButton(row.transform, "< Older", () => Step(-1));
            AddButton(row.transform, "Newer >", () => Step(1));
            AddButton(row.transform, "Print now", () =>
            {
                GazetteEdition edition = Chronicle.PrintEdition();
                if (edition != null)
                {
                    _index = -1;
                }
            });
            _llmButtonLabel = AddButton(row.transform, "LLM rewrite", () => Gazette.RequestLlmRewrite(CurrentEdition()));
            AddButton(row.transform, "Close", Hide);
        }

        private void Step(int pDelta)
        {
            int count = Chronicle.Data.editions.Count;
            if (count == 0)
            {
                return;
            }
            int current = _index < 0 ? count - 1 : _index;
            current = Mathf.Clamp(current + pDelta, 0, count - 1);
            _index = current == count - 1 ? -1 : current;
        }

        private GazetteEdition CurrentEdition()
        {
            List<GazetteEdition> editions = Chronicle.Data.editions;
            if (editions.Count == 0)
            {
                return null;
            }
            int i = _index < 0 || _index >= editions.Count ? editions.Count - 1 : _index;
            return editions[i];
        }

        // ---------------- drawing ----------------

        private void Redraw()
        {
            _drawnRevision = Chronicle.Revision;
            _drawnIndex = _index;
            for (int i = _content.childCount - 1; i >= 0; i--)
            {
                Destroy(_content.GetChild(i).gameObject);
            }

            int year = Chronicle.CurrentYear();
            List<GazetteEvent> pending = Chronicle.PendingEvents();
            string writer = Gazette.Settings.llm.enabled ? "templates + local LLM" : "templates";
            _metaLine.text = "Year " + year + "   ·   " + Chronicle.Data.editions.Count + " editions   ·   " + pending.Count + " stories waiting   ·   written by " + writer;
            _llmButtonLabel.text = Gazette.Llm != null && Gazette.Llm.Busy ? "Writing..." : "LLM rewrite";

            GazetteEdition edition = CurrentEdition();
            if (edition == null)
            {
                DrawEmpty(pending);
                return;
            }

            string status = "";
            if (edition.llm_status == "pending")
            {
                status = "   ·   the tabloid desk is rewriting this edition...";
            }
            else if (edition.llm_status == "done")
            {
                status = "   ·   rewritten by the tabloid desk";
            }
            else if (!string.IsNullOrEmpty(edition.llm_status))
            {
                status = "   ·   tabloid desk unavailable, plain edition";
            }
            string years = edition.year_from == edition.year_to ? "Year " + edition.year_from : "Years " + edition.year_from + " to " + edition.year_to;
            _editionLine.text = "Edition No. " + edition.number + " of " + Chronicle.Data.editions.Count + "   ·   " + years + status;

            List<GazetteArticle> full = edition.articles.Where(a => !a.brief).ToList();
            List<GazetteArticle> briefs = edition.articles.Where(a => a.brief).ToList();
            for (int i = 0; i < full.Count; i++)
            {
                bool lead = i == 0;
                if (!lead)
                {
                    AddRule(_content, 1f, FadedInk);
                }
                AddText(_content, full[i].headline, lead ? 34 : 24, FontStyle.Bold, lead ? TextAnchor.MiddleCenter : TextAnchor.UpperLeft, lead ? Accent : Ink);
                AddText(_content, full[i].body, lead ? 21 : 18, FontStyle.Normal, TextAnchor.UpperLeft, Ink);
            }
            if (briefs.Count > 0)
            {
                AddRule(_content, 3f, Ink);
                AddText(_content, "In Brief", 22, FontStyle.Bold, TextAnchor.MiddleCenter, Ink);
                foreach (GazetteArticle brief in briefs)
                {
                    AddText(_content, "-  " + brief.body, 16, FontStyle.Normal, TextAnchor.UpperLeft, Ink);
                }
            }
            if (pending.Count > 0 && _index < 0)
            {
                AddRule(_content, 3f, Ink);
                AddText(_content, "Stop Press", 20, FontStyle.Bold, TextAnchor.MiddleCenter, Accent);
                AddText(_content, pending.Count + " new stories have come in since this edition. They will run in the next one, or press \"Print now\".", 16, FontStyle.Italic, TextAnchor.UpperLeft, FadedInk);
            }
            _scroll.verticalNormalizedPosition = 1f;
        }

        private void DrawEmpty(List<GazetteEvent> pPending)
        {
            _editionLine.text = "No edition printed yet";
            AddText(_content, "Our Reporters Are on the Scene", 30, FontStyle.Bold, TextAnchor.MiddleCenter, Accent);
            if (pPending.Count == 0)
            {
                AddText(_content, "Nothing newsworthy has happened in this world yet. Found a kingdom, start a war or drop a meteor, and the Gazette will be there.", 19, FontStyle.Normal, TextAnchor.UpperLeft, Ink);
                return;
            }
            AddText(_content, "The first edition goes to print every " + Gazette.Settings.edition_every_years + " years. Stories gathered so far:", 19, FontStyle.Normal, TextAnchor.UpperLeft, Ink);
            foreach (GazetteEvent ev in pPending.OrderByDescending(e => e.importance).ThenBy(e => e.time).Take(30))
            {
                AddText(_content, "-  Year " + ev.year + ": " + TemplateWriter.Brief(ev), 16, FontStyle.Normal, TextAnchor.UpperLeft, Ink);
            }
        }

        // ---------------- widgets ----------------

        private Text AddText(Transform pParent, string pText, int pSize, FontStyle pStyle, TextAnchor pAnchor, Color pColor)
        {
            GameObject go = new GameObject("Text", typeof(RectTransform), typeof(Text));
            go.transform.SetParent(pParent, false);
            Text text = go.GetComponent<Text>();
            text.font = _font;
            text.fontSize = pSize;
            text.fontStyle = pStyle;
            text.alignment = pAnchor;
            text.color = pColor;
            text.horizontalOverflow = HorizontalWrapMode.Wrap;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.supportRichText = false;
            text.raycastTarget = false;
            text.lineSpacing = 1.1f;
            text.text = pText ?? "";
            return text;
        }

        private void AddRule(Transform pParent, float pHeight, Color pColor)
        {
            GameObject go = new GameObject("Rule", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
            go.transform.SetParent(pParent, false);
            Image image = go.GetComponent<Image>();
            image.color = pColor;
            image.raycastTarget = false;
            LayoutElement le = go.GetComponent<LayoutElement>();
            le.preferredHeight = pHeight;
            le.minHeight = pHeight;
        }

        private Text AddButton(Transform pParent, string pLabel, UnityAction pAction)
        {
            GameObject go = new GameObject("Button", typeof(RectTransform), typeof(Image), typeof(Button));
            go.transform.SetParent(pParent, false);
            go.GetComponent<Image>().color = ButtonColor;
            Button button = go.GetComponent<Button>();
            ColorBlock colors = button.colors;
            colors.highlightedColor = new Color(1.25f, 1.2f, 1.1f, 1f);
            colors.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
            button.colors = colors;
            button.onClick.AddListener(() =>
            {
                try
                {
                    pAction();
                }
                catch (Exception e)
                {
                    Gazette.LogWarning("Button '" + pLabel + "' failed: " + e);
                }
            });
            Text label = AddText(go.transform, pLabel, 17, FontStyle.Bold, TextAnchor.MiddleCenter, new Color(0.97f, 0.93f, 0.84f, 1f));
            RectTransform labelRect = (RectTransform)label.transform;
            labelRect.anchorMin = Vector2.zero;
            labelRect.anchorMax = Vector2.one;
            labelRect.offsetMin = Vector2.zero;
            labelRect.offsetMax = Vector2.zero;
            return label;
        }
    }
}
