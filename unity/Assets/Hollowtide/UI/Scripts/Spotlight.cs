using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The guided start's spotlight (12 Nov, docs/DESIGN.md "the guided start"): while a guided step lists what
    // it allows, the screen shows only that control, lit, and nothing else takes a click. Hidden, not greyed.
    // Runs last in the frame, after every panel refreshed itself, so what it hides stays hidden on screen.
    // In the world nothing is refused for its position (12 Nov, free steps): a valid click for the tool in hand
    // is built where the player chose. A step with no list (old First Night) leaves the screen alone.
    public class Spotlight
    {
        // Panels with nothing for a guided step: hidden whole.
        public static readonly string[] Never = { "FocusRow", "Minimap", "Group", "GroupList", "Stamps", "PileMenu", "AdminPanel", "EnemyCard", "night holder" };
        // Panels whose buttons are sorted one by one.
        static readonly string[] Sorted = { "TopStrip", "HeroPanel", "Selection", "StatsCard", "ThingCard" };

        // The token a button needs, by its name; null: always free (the menu, the sound toggles, a panel's close).
        public static string TokenOf(string name)
        {
            if (name == null) return null;
            if (name.StartsWith("rule")) return "card:target";
            if (name.StartsWith("card ")) name = name.Substring(5);   // the one card's buttons: "card upgrade", "card gate"
            switch (name)
            {
                case "pause": return "card:pause";
                case "gate": return "card:makegate";   // Make gate on a wall piece, Back to wall on a gate (19 Nov)
                case "dismantle": return null;   // Take down is always free, on every step (1 Dec, his words: "always present")
                case "edit": return "card:edit";
                case "upgrade": return "card:upgrade";
                case "keep": return "card:keep";
                case "find": return "card:find";
                case "pick": return "card:pick";
                case "pause building": return "card:pause";
                case "rebuild": return "card:rebuild";
                case "grow": return "core:grow";
                case "weapon": return "hero:weapon";
                case "call": case "release": return "hero:call";
                case "tech": case "admin": case "fullscreen": case "night holder": case "hit": return "never";   // hit: the red alert badge
            }
            if (name.StartsWith("speed ") || name.StartsWith("alert ")) return "never";
            return null;
        }

        // What the build bar shows on a guided step: its "bar:<kind>" tokens, and a token that is a bar kind's own name (a
        // belt step allows the belt by its name). isBarKind says whether a word names a row of the bar.
        public static List<string> BarOf(UiTutorial t, System.Func<string, bool> isBarKind)
        {
            var kinds = new List<string>(t.bar);
            foreach (var a in t.allow)
            {
                if (a.StartsWith("bar:") && !kinds.Contains(a.Substring(4))) kinds.Add(a.Substring(4));
                if (a.IndexOf(':') < 0 && isBarKind(a) && !kinds.Contains(a)) kinds.Add(a);
            }
            return kinds;
        }

        // Any building may be opened on any step (12 Nov, guided steps are free); its card still shows only the
        // buttons the step allows. Kept as the one place to change it back.
        public static bool MaySelect(UiTutorial t, int id, string kind) => true;

        // The hero panel shows when the step asks something of the hero beyond walking.
        public static bool HeroShown(UiTutorial t)
        {
            foreach (var a in t.allow) if (a.StartsWith("hero:") && a != "hero:move") return true;
            return false;
        }

        readonly Transform[] roots;
        readonly RectTransform layer;
        readonly List<Image> frames = new List<Image>();
        bool wasGuided;

        public Spotlight(Transform canvas, Transform safeRoot)
        {
            roots = new[] { safeRoot, canvas };
            layer = UiKit.Rect("Spotlight", safeRoot);
            layer.Fill();
        }

        Transform Find(string name)
        {
            foreach (var r in roots) { var t = r.Find(name); if (t != null) return t; }
            return null;
        }

        // Hidden through a CanvasGroup (no alpha, no clicks), never SetActive: the panels switch their own pieces
        // on and off every frame, and this must not fight them or leave a piece off when the step changes.
        readonly HashSet<CanvasGroup> hiddenNow = new HashSet<CanvasGroup>(), hiddenLast = new HashSet<CanvasGroup>();
        void Hide(GameObject g)
        {
            if (g == null) return;
            var cg = g.GetComponent<CanvasGroup>() ?? g.AddComponent<CanvasGroup>();
            cg.alpha = 0f; cg.blocksRaycasts = false; cg.interactable = false;
            hiddenNow.Add(cg);
        }

        void ShowAgain()
        {
            foreach (var cg in hiddenLast)
                if (cg != null && !hiddenNow.Contains(cg)) { cg.alpha = 1f; cg.blocksRaycasts = true; cg.interactable = true; }
            hiddenLast.Clear();
            foreach (var cg in hiddenNow) hiddenLast.Add(cg);
            hiddenNow.Clear();
        }

        // Once a frame, last. lit: the screen rects to light (the step's new bar buttons), from the caller. litTokens: the
        // tokens this step brings in (KeyHintPlan.Lit); a card or hero button it only still allows is shown, not lit.
        public void Apply(UiTutorial t, List<Rect> lit, ICollection<string> litTokens = null)
        {
            int used = 0;
            if (!t.Guided)
            {
                if (wasGuided) { ShowAgain(); wasGuided = false; }
                Frames(0);
                return;
            }
            wasGuided = true;
            layer.SetAsLastSibling();
            foreach (var name in Never) if (!KeyHintPlan.StepKeepsPanel(name, t.allow)) Hide(Find(name)?.gameObject);   // FTT-479: a step that allows "focus" keeps the Focus first row
            if (!HeroShown(t)) Hide(Find("HeroPanel")?.gameObject);
            // The red "stopped buildings" badge is not a button of its own: hidden by name (12 Nov, a "1" showed on a step).
            var strip = Find("TopStrip");
            if (strip != null) foreach (var tr in strip.GetComponentsInChildren<RectTransform>(true)) if (tr.name == "red badge") Hide(tr.gameObject);
            foreach (var name in Sorted)
            {
                var root = Find(name);
                if (root == null || !root.gameObject.activeInHierarchy) continue;
                foreach (var b in root.GetComponentsInChildren<Button>(false))
                {
                    string token = TokenOf(b.name);
                    if (token == null) continue;
                    if (token != "never" && t.allow.Contains(token)) { if (litTokens == null || litTokens.Contains(token)) lit.Add(ScreenRect((RectTransform)b.transform)); continue; }
                    Hide(b.gameObject);
                }
            }
            ShowAgain();   // whatever this step no longer hides comes back
            // A soft gold frame, breathing, round each lit control.
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5f);
            // The lit rect is in screen pixels; the frame is placed in the layer's own units from the same corners,
            // so it matches the target at any canvas scale (Pad units of margin round it).
            foreach (var r in lit)
            {
                var f = Frame(used++);
                Vector2 a = layer.InverseTransformPoint(new Vector3(r.xMin, r.yMin, 0f));
                Vector2 b = layer.InverseTransformPoint(new Vector3(r.xMax, r.yMax, 0f));
                f.rectTransform.anchoredPosition = Vector2.zero;
                f.rectTransform.localPosition = new Vector3((a.x + b.x) / 2f, (a.y + b.y) / 2f, 0f);
                f.rectTransform.sizeDelta = new Vector2(Mathf.Abs(b.x - a.x) + 2f * Pad, Mathf.Abs(b.y - a.y) + 2f * Pad);
                var c = UiKit.Gold; c.a = pulse; f.GetComponent<Outline>().effectColor = c;
            }
            Frames(used);
        }

        // Margin round a lit control, in canvas units.
        public const float Pad = 5f;

        // The frames drawn this frame, in screen pixels, without their margin (for the frame against target check).
        public List<Rect> FrameRects()
        {
            var list = new List<Rect>();
            foreach (var f in frames)
            {
                if (!f.gameObject.activeSelf) continue;
                var r = ScreenRect(f.rectTransform);
                float m = Pad * f.rectTransform.lossyScale.x;
                list.Add(Rect.MinMaxRect(r.xMin + m, r.yMin + m, r.xMax - m, r.yMax - m));
            }
            return list;
        }

        Image Frame(int i)
        {
            while (frames.Count <= i)
            {
                var img = UiKit.Image("lit", layer, new Color(1f, 0.85f, 0.4f, 0.08f));
                img.raycastTarget = false;
                img.rectTransform.anchorMin = img.rectTransform.anchorMax = img.rectTransform.pivot = new Vector2(0.5f, 0.5f);
                var o = img.gameObject.AddComponent<Outline>();
                o.effectDistance = new Vector2(3f, -3f);
                frames.Add(img);
            }
            frames[i].gameObject.SetActive(true);
            return frames[i];
        }

        void Frames(int used) { for (int i = used; i < frames.Count; i++) frames[i].gameObject.SetActive(false); }

        static readonly Vector3[] corners = new Vector3[4];
        public static Rect ScreenRect(RectTransform rt)
        {
            rt.GetWorldCorners(corners);
            return Rect.MinMaxRect(corners[0].x, corners[0].y, corners[2].x, corners[2].y);
        }
    }
}
