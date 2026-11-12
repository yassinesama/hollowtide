using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The guided start's spotlight (12 Nov, docs/DESIGN.md "the guided start"): while a guided step lists what
    // it allows, the screen shows only that control, lit, and nothing else takes a click. Hidden, not greyed.
    // Runs last in the frame, after every panel refreshed itself, so what it hides stays hidden on screen.
    // The sim refuses anything else with guided_step or guided_spot, so a key or a click that slips past is
    // still a no with words. A step with no list (old First Night) leaves the screen alone.
    public class Spotlight
    {
        // Panels with nothing for a guided step: hidden whole.
        public static readonly string[] Never = { "FocusRow", "Minimap", "Group", "GroupList", "Stamps", "PileMenu", "AdminPanel", "EnemyCard", "night holder" };
        // Panels whose buttons are sorted one by one.
        static readonly string[] Sorted = { "TopStrip", "HeroPanel", "Selection", "StatsCard" };

        // The token a button needs, by its name; null: always free (the menu, the sound toggles, a panel's close).
        public static string TokenOf(string name)
        {
            if (name == null) return null;
            if (name.StartsWith("rule")) return "card:target";
            switch (name)
            {
                case "dismantle": return "card:takedown";
                case "edit": return "card:edit";
                case "upgrade": return "card:reinforce";
                case "keep": return "card:keep";
                case "find": return "card:find";
                case "pick": return "card:pick";
                case "pause building": return "card:pause";
                case "rebuild": return "card:rebuild";
                case "grow": return "core:grow";
                case "recall": return "hero:recall";
                case "weapon": return "hero:weapon";
                case "call": case "release": return "hero:call";
                case "tech": case "admin": case "fullscreen": case "night holder": case "hit": return "never";   // hit: the red alert badge
            }
            if (name.StartsWith("speed ") || name.StartsWith("alert ")) return "never";
            return null;
        }

        // What the build bar shows on a guided step: its "bar:<kind>" tokens, and the belt for a belt step.
        public static List<string> BarOf(UiTutorial t)
        {
            var kinds = new List<string>(t.bar);
            foreach (var a in t.allow)
            {
                if (a.StartsWith("bar:") && !kinds.Contains(a.Substring(4))) kinds.Add(a.Substring(4));
                if (a == "belt" && !kinds.Contains("belt")) kinds.Add("belt");
            }
            return kinds;
        }

        // A building the step lets the player open: select:<kind> or select:<id>.
        public static bool MaySelect(UiTutorial t, int id, string kind) =>
            !t.Guided || t.allow.Contains("select:" + id) || (kind != null && t.allow.Contains("select:" + kind));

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

        // Once a frame, last. lit: the screen rects to light (the step's bar buttons), from the caller.
        public void Apply(UiTutorial t, List<Rect> lit)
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
            foreach (var name in Never) Hide(Find(name)?.gameObject);
            if (!HeroShown(t)) Hide(Find("HeroPanel")?.gameObject);
            foreach (var name in Sorted)
            {
                var root = Find(name);
                if (root == null || !root.gameObject.activeInHierarchy) continue;
                foreach (var b in root.GetComponentsInChildren<Button>(false))
                {
                    string token = TokenOf(b.name);
                    if (token == null) continue;
                    if (token != "never" && t.allow.Contains(token)) { lit.Add(ScreenRect((RectTransform)b.transform)); continue; }
                    Hide(b.gameObject);
                }
            }
            ShowAgain();   // whatever this step no longer hides comes back
            // A soft gold frame, breathing, round each lit control.
            float pulse = 0.55f + 0.45f * Mathf.Sin(Time.unscaledTime * 5f);
            var canvas = layer.GetComponentInParent<Canvas>();
            float k = canvas != null && canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            foreach (var r in lit)
            {
                var f = Frame(used++);
                f.rectTransform.position = r.center;
                f.rectTransform.sizeDelta = new Vector2(r.width / k + 10f, r.height / k + 10f);
                var c = UiKit.Gold; c.a = pulse; f.GetComponent<Outline>().effectColor = c;
            }
            Frames(used);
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
