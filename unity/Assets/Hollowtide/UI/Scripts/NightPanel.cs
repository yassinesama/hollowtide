using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The end of night panel (16 Nov, Yassine tunes waves by replaying a night): few words, pictures first. The Hearthfire's
    // health lost as a bar (what the fire and walls took in its tip), the time, then one line per defence: its picture with
    // its kills as a small count, a bar as long as its share of the night's damage, "1240, 46%" beside it, biggest first
    // ("give me the total damage dealt ... and the percentage it was of total"); what got through (enemy icons with counts),
    // the hero's deaths and the walls lost, then Replay this night (R) and Go on to the day. On a defeat it stands in for the
    // game over screen: Replay this night and Restart.
    public class NightPanel
    {
        const int MaxIcons = 6, MaxShares = 5;
        const float ShareRowH = 34f, BarW = 300f;
        readonly UiCatalog catalog;
        readonly RectTransform root;
        readonly Text title, attempt, clock, fireWords, losses, nothingThrough, dealtTitle;
        readonly Image fireFill;
        readonly List<(Image icon, Text count)> through = new List<(Image, Text)>();
        readonly List<(Image icon, Text kills, Image bar, Text words)> shares = new List<(Image, Text, Image, Text)>();
        readonly Text secondText;
        string shownKey, dismissedKey;
        bool lostShown;
        string takenTip = "";

        public System.Action OnReplay, OnRestart;
        // Set each frame: this run's loss goes on the leaderboard, so the second button leads to the score, not a restart.
        public bool ScoreNext;
        // The game can go back to this night's dusk (sim CanRetryNight): else Replay looks unavailable, its tooltip says why.
        public bool CanReplay = true;
        Button replayButton;
        public bool Showing => root.gameObject.activeSelf;
        public string Words => Showing ? title.text + " | " + clock.text + " | " + fireWords.text + " | " + dealtTitle.text + " | " + losses.text : null;   // shots

        public NightPanel(Transform canvas, UiCatalog catalog)
        {
            this.catalog = catalog;
            var dim = UiKit.Image("NightPanel", canvas, new Color(0, 0, 0, 0.55f));
            dim.raycastTarget = true;
            root = dim.rectTransform.Fill();
            var panel = UiLook.Card("panel", dim.transform);   // the card look (19 Nov)
            var p = panel.rectTransform;
            // Low enough that the dawn banner and its lines above never sit on its top edge (16 Nov, world's replay picture).
            p.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, -60), new Vector2(620, 560));

            title = UiKit.Label("title", p, "", 34, UiKit.Gold, TextAnchor.UpperLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -18), new Vector2(-48, 40));
            attempt = UiKit.Label("attempt", p, "", 16, UiKit.TextDim, TextAnchor.UpperRight, true);
            attempt.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -22), new Vector2(-48, 22));
            clock = UiKit.Label("clock", p, "", 16, UiKit.Text, TextAnchor.UpperRight);
            clock.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-24, -44), new Vector2(-48, 22));

            // The fire bar: dark track, red share lost, the words under it; what the fire and the walls took in its tip.
            var track = UiKit.Image("fire track", p, new Color(0.25f, 0.2f, 0.16f, 1f));
            track.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -78), new Vector2(-48, 18));
            track.raycastTarget = true;
            UiKit.AddTip(track.gameObject, () => takenTip);
            fireFill = UiKit.Image("fire lost", track.transform, UiKit.Bad);
            fireFill.raycastTarget = false;
            fireFill.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, new Vector2(0, 0));
            fireWords = UiKit.Label("fire words", p, "", 14, UiKit.Text, TextAnchor.UpperLeft);
            fireWords.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -100), new Vector2(-48, 20));

            // One line per defence, biggest share first.
            dealtTitle = UiKit.Label("dealt", p, "", 13, UiKit.TextDim, TextAnchor.UpperLeft, true);
            dealtTitle.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, -128), new Vector2(-48, 18));
            for (int i = 0; i < MaxShares; i++)
            {
                float y = -150 - i * ShareRowH;
                var icon = UiKit.Image("defence", p, Color.white);
                icon.raycastTarget = true;
                icon.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24, y), new Vector2(30, 30));
                var kills = UiKit.Label("kills", icon.transform, "", 11, UiKit.Text, TextAnchor.LowerRight, true);
                kills.rectTransform.Fill();
                kills.rectTransform.offsetMin = new Vector2(0, -6); kills.rectTransform.offsetMax = new Vector2(6, 0);
                kills.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.95f);
                var bar = UiKit.Image("share", p, UiKit.Gold);
                bar.raycastTarget = false;
                bar.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(64, y - 9), new Vector2(0, 12));
                var words = UiKit.Label("damage", p, "", 14, UiKit.Text, TextAnchor.MiddleLeft, true);
                words.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(64, y), new Vector2(200, 30));
                int slot = i;
                UiKit.AddTip(icon.gameObject, () => slot < shareNames.Count ? shareNames[slot] : "");
                shares.Add((icon, kills, bar, words));
            }

            float throughY = -150 - MaxShares * ShareRowH - 8;
            Row(p, "Got through", throughY, through);
            nothingThrough = UiKit.Label("nothing", p, "Nothing got through", 15, UiKit.Good, TextAnchor.MiddleLeft, true);
            nothingThrough.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, throughY - 24), new Vector2(-48, 40));

            losses = UiKit.Label("losses", p, "", 15, UiKit.Text, TextAnchor.UpperLeft);
            losses.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, throughY - 92), new Vector2(-48, 22));

            var replay = UiKit.Button("replay", p, "Replay this night (R)", 18, () => OnReplay?.Invoke());
            replayButton = replay;
            UiKit.AddTip(replay.gameObject, () => CanReplay ? null : "There is no night to replay yet");
            replay.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(-128, 22), new Vector2(240, 48));
            var second = UiKit.Button("go on", p, "Go on to the day", 18, Second);
            second.GetComponent<RectTransform>().Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(128, 22), new Vector2(240, 48));
            secondText = second.GetComponentInChildren<Text>();
            UiLook.Fonts(panel.transform);
            root.gameObject.SetActive(false);
        }

        // The words under each picture, for the tip.
        readonly List<string> shareNames = new List<string>(), throughNames = new List<string>();
        void Row(RectTransform p, string label, float y, List<(Image, Text)> into)
        {
            var l = UiKit.Label(label, p, label, 13, UiKit.TextDim, TextAnchor.UpperLeft, true);
            l.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(24, y), new Vector2(-48, 18));
            for (int i = 0; i < MaxIcons; i++)
            {
                // Big enough to recognise, its name on hover or tap.
                var icon = UiKit.Image("icon", p, Color.white);
                icon.raycastTarget = true;
                icon.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24 + i * 96, y - 20), new Vector2(50, 50));
                var count = UiKit.Label("count", p, "", 20, UiKit.Text, TextAnchor.MiddleLeft, true);
                count.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(24 + i * 96 + 54, y - 25), new Vector2(40, 40));
                int slot = into.Count;
                UiKit.AddTip(icon.gameObject, () => slot < throughNames.Count ? throughNames[slot] : "");
                into.Add((icon, count));
            }
        }

        void Second()
        {
            // A lost run that goes on the leaderboard (21 Nov): the panel steps aside for the end of run screen (RunEnd).
            if (lostShown && ScoreNext) { dismissedKey = shownKey; lostShown = false; root.gameObject.SetActive(false); return; }
            if (lostShown) { OnRestart?.Invoke(); return; }
            dismissedKey = shownKey;   // Go on to the day: this night's panel stays closed
            root.gameObject.SetActive(false);
        }

        // True while it covers a defeat (the game over screen then stays away).
        public bool CoversDefeat => Showing && lostShown;

        string NameOf(string k) => k == NightResultPlan.Hero ? "The hero" : catalog.Row(k)?.label ?? (k == NightResultPlan.Other ? "Other" : char.ToUpperInvariant(k[0]) + k.Substring(1).Replace('_', ' '));
        (UiIcons.Group, string) PictureOf(string k) => k == NightResultPlan.Hero ? (UiIcons.Group.Units, "hero") : catalog.Row(k) != null ? (UiIcons.Group.Buildings, k) : (UiIcons.Group.Units, k);

        // Every frame. The panel opens for a new result, stays until Go on to the day (or a replay), and stands in for
        // game over on a defeat.
        public void Refresh(UiNightResult r, UiPhase phase = UiPhase.Day)
        {
            if (r == null) { root.gameObject.SetActive(false); return; }
            if (replayButton != null) { var g = replayButton.GetComponent<CanvasGroup>() ?? replayButton.gameObject.AddComponent<CanvasGroup>(); g.alpha = CanReplay ? 1f : 0.45f; }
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
            // "Cleared in 1:42" or "Ended at the cap, 3 left: 2 runners, 1 bat" (16 Nov), the plain time while the game does not say.
            clock.text = string.IsNullOrEmpty(r.endedBy) ? NightResultPlan.Clock(r.seconds) : NightLeftPlan.EndWords(r.endedBy, r.seconds, r.leftAtEnd, catalog.EnemyName);
            clock.color = r.endedBy == "cap" ? UiKit.Flame : UiKit.Text;
            float share = NightResultPlan.FireShare(r);
            fireFill.rectTransform.anchorMax = new Vector2(share, 1);
            fireFill.rectTransform.sizeDelta = Vector2.zero;
            fireWords.text = NightResultPlan.FireWords(r);
            takenTip = NightResultPlan.TakenWords(r);

            dealtTitle.text = NightResultPlan.DealtTitle(r);
            bool damageKnown = dealtTitle.text != "Killed by";
            var list = NightResultPlan.Shares(r, MaxShares);
            shareNames.Clear();
            for (int i = 0; i < shares.Count; i++)
            {
                var (icon, kills, bar, words) = shares[i];
                bool on = i < list.Count;
                icon.enabled = on; kills.enabled = on; bar.enabled = on; words.enabled = on;
                if (!on) continue;
                var s = list[i];
                var (g, k) = PictureOf(s.kind);
                UiIcons.Apply(icon, g, k, Color.gray);
                kills.text = s.kills > 0 ? s.kills.ToString() : "";
                float w = Mathf.Max(4f, BarW * s.share);
                bar.rectTransform.sizeDelta = new Vector2(w, 12);
                words.rectTransform.anchoredPosition = new Vector2(64 + w + 8, words.rectTransform.anchoredPosition.y);
                words.text = NightResultPlan.ShareWords(s, damageKnown);
                shareNames.Add(NameOf(s.kind) + ": " + s.kills + " killed" + (damageKnown ? ", " + s.damage + " damage, " + Mathf.RoundToInt(s.share * 100f) + "% of the night's" : ""));
            }

            var got = NightResultPlan.Top(r.through, MaxIcons);
            Fill(through, got, k => (UiIcons.Group.Enemies, k));
            throughNames.Clear();
            foreach (var (k, n) in got) { var nm = catalog.EnemyName(k); throughNames.Add(char.ToUpperInvariant(nm[0]) + nm.Substring(1) + ": " + n + " reached the main base"); }
            nothingThrough.gameObject.SetActive(got.Count == 0);
            nothingThrough.text = NightResultPlan.NothingThroughWords(r);
            nothingThrough.color = NightResultPlan.FireHit(r) ? UiKit.Flame : UiKit.Good;
            losses.text = string.Join(".   ", NightResultPlan.Losses(r));
            secondText.text = r.lost ? (ScoreNext ? "See your score" : "Restart the game") : "Go on to the day";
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
