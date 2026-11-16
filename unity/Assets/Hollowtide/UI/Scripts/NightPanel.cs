using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The end of night panel (16 Nov, Yassine tunes waves by replaying a night): few words, pictures first. The Hearthfire's
    // health lost as a bar, the time, what killed how many (defence icons with counts), what got through (enemy icons with
    // counts), the hero's deaths and the walls lost, then two big buttons: Replay this night (R) and Go on to the day.
    // On a defeat it stands in for the game over screen: Replay this night and Restart.
    public class NightPanel
    {
        const int MaxIcons = 6;
        readonly UiCatalog catalog;
        readonly RectTransform root;
        readonly Text title, attempt, clock, fireWords, losses, nothingThrough;
        readonly Image fireFill;
        readonly List<(Image icon, Text count)> kills = new List<(Image, Text)>(), through = new List<(Image, Text)>();
        readonly Text secondText;
        string shownKey, dismissedKey;
        bool lostShown;

        public System.Action OnReplay, OnRestart;
        public bool Showing => root.gameObject.activeSelf;
        public string Words => Showing ? title.text + " | " + clock.text + " | " + fireWords.text + " | " + losses.text : null;   // shots

        public NightPanel(Transform canvas, UiCatalog catalog)
        {
            this.catalog = catalog;
            var dim = UiKit.Image("NightPanel", canvas, new Color(0, 0, 0, 0.55f));
            dim.raycastTarget = true;
            root = dim.rectTransform.Fill();
            var panel = UiKit.Framed("panel", dim.transform, UiKit.Panel);
            var p = panel.rectTransform;
            // Low enough that the dawn banner and its lines above never sit on its top edge (16 Nov, world's replay picture).
            p.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(620, 440));

            title = UiKit.Label("title", p, "", 34, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -18), new Vector2(-48, 40));
            attempt = UiKit.Label("attempt", p, "", 16, UiKit.TextDim, TextAnchor.UpperRight, true);
            attempt.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -22), new Vector2(-48, 22));
            clock = UiKit.Label("clock", p, "", 16, UiKit.Text, TextAnchor.UpperRight);
            clock.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -44), new Vector2(-48, 22));

            // The fire bar: dark track, red share lost, the words under it.
            var track = UiKit.Image("fire track", p, new Color(0.25f, 0.2f, 0.16f, 1f));
            track.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -78), new Vector2(-48, 18));
            fireFill = UiKit.Image("fire lost", track.transform, UiKit.Bad);
            fireFill.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(0, 0));
            fireWords = UiKit.Label("fire words", p, "", 14, UiKit.Text, TextAnchor.UpperLeft);
            fireWords.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -100), new Vector2(-48, 20));

            Row(p, "Killed by", -132, kills);
            Row(p, "Got through", -222, through);
            nothingThrough = UiKit.Label("nothing", p, "Nothing got through", 15, UiKit.Good, TextAnchor.MiddleLeft, true);
            nothingThrough.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -246), new Vector2(-48, 40));

            losses = UiKit.Label("losses", p, "", 15, UiKit.Text, TextAnchor.UpperLeft);
            losses.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -318), new Vector2(-48, 22));

            var replay = UiKit.Button("replay", p, "Replay this night (R)", 18, () => OnReplay?.Invoke());
            replay.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-128, 22), new Vector2(240, 48));
            var second = UiKit.Button("go on", p, "Go on to the day", 18, Second);
            second.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(128, 22), new Vector2(240, 48));
            secondText = second.GetComponentInChildren<Text>();
            root.gameObject.SetActive(false);
        }

        // The name under each picture, for the tip: kills and through share the slot numbers of their own row.
        readonly List<string> killNames = new List<string>(), throughNames = new List<string>();
        void Row(RectTransform p, string label, float y, List<(Image, Text)> into)
        {
            var names = into == kills ? killNames : throughNames;
            var l = UiKit.Label(label, p, label, 13, UiKit.TextDim, TextAnchor.UpperLeft, true);
            l.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, y), new Vector2(-48, 18));
            for (int i = 0; i < MaxIcons; i++)
            {
                // Big enough to recognise (16 Nov, design: one small icon and "11"), its name on hover or tap.
                var icon = UiKit.Image("icon", p, Color.white);
                icon.raycastTarget = true;
                icon.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24 + i * 96, y - 20), new Vector2(60, 60));
                var count = UiKit.Label("count", p, "", 22, UiKit.Text, TextAnchor.MiddleLeft, true);
                count.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24 + i * 96 + 62, y - 30), new Vector2(40, 40));
                int slot = into.Count;
                UiKit.AddTip(icon.gameObject, () => slot < names.Count && names[slot] != null ? names[slot] : "");
                into.Add((icon, count));
            }
        }

        void Second()
        {
            if (lostShown) { OnRestart?.Invoke(); return; }
            dismissedKey = shownKey;   // Go on to the day: this night's panel stays closed
            root.gameObject.SetActive(false);
        }

        // True while it covers a defeat (the game over screen then stays away).
        public bool CoversDefeat => Showing && lostShown;

        // Every frame. The panel opens for a new result, stays until Go on to the day (or a replay), and stands in for
        // game over on a defeat.
        public void Refresh(UiNightResult r, UiPhase phase = UiPhase.Day)
        {
            if (r == null) { root.gameObject.SetActive(false); return; }
            // A held night's panel belongs to its dawn and day: once the next dusk comes it closes by itself (16 Nov, world's
            // abbey run: the opening's result stayed open over night 1). A lost one waits for his choice.
            if (!r.lost && phase != UiPhase.Day) { root.gameObject.SetActive(false); return; }
            string key = r.night + ":" + r.attempt + ":" + r.lost;
            if (key == dismissedKey) { root.gameObject.SetActive(false); return; }
            root.gameObject.SetActive(true);
            root.SetAsLastSibling();
            if (key == shownKey) return;
            shownKey = key; lostShown = r.lost;

            title.text = NightResultPlan.Title(r);
            title.color = r.lost ? UiKit.Bad : UiKit.Gold;
            attempt.text = NightResultPlan.Attempt(r.attempt);
            clock.text = NightResultPlan.Clock(r.seconds);
            float share = NightResultPlan.FireShare(r);
            fireFill.rectTransform.anchorMax = new Vector2(share, 1);
            fireFill.rectTransform.sizeDelta = Vector2.zero;
            fireWords.text = NightResultPlan.FireWords(r);
            var killed = NightResultPlan.Top(NightResultPlan.ByKiller(r.killsBy), MaxIcons);
            Fill(kills, killed, k => k == NightResultPlan.Hero ? (UiIcons.Group.Units, "hero") : catalog.Row(k) != null ? (UiIcons.Group.Buildings, k) : (UiIcons.Group.Units, k));
            killNames.Clear();
            foreach (var (k, n) in killed) killNames.Add((k == NightResultPlan.Hero ? "The hero" : catalog.Row(k)?.label ?? (k == NightResultPlan.Other ? "Other" : char.ToUpperInvariant(k[0]) + k.Substring(1).Replace('_', ' '))) + ": " + n + " killed");
            var got = NightResultPlan.Top(r.through, MaxIcons);
            Fill(through, got, k => (UiIcons.Group.Enemies, k));
            throughNames.Clear();
            foreach (var (k, n) in got) { var nm = catalog.EnemyName(k); throughNames.Add(char.ToUpperInvariant(nm[0]) + nm.Substring(1) + ": " + n + " reached the fire"); }
            nothingThrough.gameObject.SetActive(got.Count == 0);
            losses.text = string.Join(".   ", NightResultPlan.Losses(r));
            secondText.text = r.lost ? "Restart the game" : "Go on to the day";
        }

        void Fill(List<(Image icon, Text count)> slots, List<(string kind, int count)> list, System.Func<string, (UiIcons.Group, string)> picture)
        {
            for (int i = 0; i < slots.Count; i++)
            {
                bool on = i < list.Count;
                slots[i].icon.enabled = on; slots[i].count.enabled = on;
                if (!on) continue;
                var (g, k) = picture(list[i].kind);
                UiIcons.Apply(slots[i].icon, g, k, Color.gray);
                slots[i].count.text = list[i].count.ToString();
            }
        }

        // A replay or a new run: the next result opens it again.
        public void Reset() { shownKey = null; dismissedKey = null; root.gameObject.SetActive(false); }
    }
}
