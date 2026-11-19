using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The one wave panel at the top centre (18 Nov evening, Yassine: the Tonight chip, the day attack line and Enemies left all told
    // the next wave). It always answers "what is coming and what is left", in the one card's look: by day what comes tonight, a day
    // attack with its countdown and side, and in a fight what is left per kind with a bar draining. Each kind is a picture with its
    // count, a boss framed in gold; Find walks the camera there. The dusk banner and the advice line stack under it (Bottom).
    public class WavePanel
    {
        const int MaxKinds = 7;
        const float W = 560f, H = 100f, TileS = 34f;   // room for the count badges above the bar (22:51 shot: the bar hid them)
        readonly UiCatalog catalog;
        readonly RectTransform root, barBack, capTrack;
        readonly Text title, words, phase, foldText;
        bool folded;
        const string FoldKey = "hollowtide.ui.waveFolded";   // his choice, kept across nights and games
        readonly Image barFill, capFill;
        readonly Button find;
        readonly List<UiLook.Tile> tiles = new List<UiLook.Tile>();
        readonly List<string> names = new List<string>();
        readonly List<string> aliveKinds = new List<string>();
        readonly List<int> dayRifts = new List<int>();
        static readonly List<string> NoneAlive = new List<string>();
        WavePlan.Mode mode;
        UiState last;
        int lastFound = -1, peak, peakDay = -1;
        public System.Action<Vector2> OnFind;
        public bool Showing => root.gameObject.activeSelf;
        // How far down from the top it reaches, in canvas units; 0 while hidden (the banner, the advice and toasts stack below).
        public float Bottom => Showing ? -root.anchoredPosition.y + root.sizeDelta.y + 8f : 0f;
        public string Words => Showing ? title.text + ": " + words.text : null;   // shots

        public WavePanel(Transform canvas, UiCatalog catalog)
        {
            this.catalog = catalog;
            root = UiLook.Frame("WavePanel", canvas);
            root.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(W, H));
            title = UiLook.Label("title", root, "", 17, UiKit.Gold, TextAnchor.MiddleLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(18, -10), new Vector2(170, 22));
            words = UiLook.Label("words", root, "", 13, UiKit.Text, TextAnchor.MiddleLeft);
            words.horizontalOverflow = HorizontalWrapMode.Overflow;
            words.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(18, -10), new Vector2(-70, 22));
            // The phase news in one short line (18 Nov evening: the old dusk and dawn banner is gone, its news lives here).
            phase = UiLook.Label("phase", root, "", 13, UiKit.Flame, TextAnchor.MiddleLeft);
            phase.horizontalOverflow = HorizontalWrapMode.Overflow;
            phase.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(18, -32), new Vector2(-36, 18));
            // "-" folds it to one slim line, "+" opens it again (Yassine: shrink it).
            var fold = UiKit.Button("fold", root, "-", 15, () => { folded = !folded; try { PlayerPrefs.SetInt(FoldKey, folded ? 1 : 0); PlayerPrefs.Save(); } catch { } });
            fold.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-10, -8), new Vector2(24, 22));
            foldText = fold.GetComponentInChildren<Text>();
            UiKit.AddTip(fold.gameObject, () => folded ? "Show the wave in full" : "Fold the wave to one line");
            try { folded = PlayerPrefs.GetInt(FoldKey, 0) == 1; } catch { folded = false; }
            for (int i = 0; i < MaxKinds; i++)
            {
                var t = UiLook.MakeTile(root, TileS);
                t.rect.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(18 + i * (TileS + 22f), -38), new Vector2(TileS, TileS));
                t.fill.raycastTarget = true;
                int slot = i;
                UiKit.AddTip(t.rect.gameObject, () => slot < names.Count ? names[slot] : "");
                tiles.Add(t);
            }
            find = UiKit.Button("find", root, "Find", 13, FindNext);
            find.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-16, -42), new Vector2(64, 28));
            UiKit.AddTip(find.gameObject, () => mode == WavePlan.Mode.Fight ? "Find: the camera goes to the next enemy left, one per click" : "Find: the camera goes to the rift it comes from");
            // The fight's bar: what is left of the most seen this night.
            var back = UiLook.Round("left bar", root, UiLook.InkDeep);
            barBack = back.rectTransform;
            barBack.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 9), new Vector2(-36, 6));
            barFill = UiLook.Round("left", barBack, UiKit.Bad);
            barFill.rectTransform.anchorMin = Vector2.zero; barFill.rectTransform.anchorMax = Vector2.one;
            barFill.rectTransform.offsetMin = barFill.rectTransform.offsetMax = Vector2.zero;
            // The last minute before the night ends anyway: a thin flame line.
            capTrack = UiKit.Image("cap", root, new Color(0.2f, 0.16f, 0.12f, 1f)).rectTransform;
            capTrack.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 0), new Vector2(0, 4), new Vector2(-36, 3));
            capFill = UiKit.Image("cap left", capTrack, UiKit.Flame);
            capFill.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            UiKit.AddTip(capTrack.gameObject, () => "The night ends here even if some are left");
            root.gameObject.SetActive(false);
        }

        void FindNext()
        {
            if (last == null) return;
            if (mode == WavePlan.Mode.Fight)
            {
                if (last.enemyCount <= 0) return;
                lastFound = NightLeftPlan.Next(last.enemyCount, lastFound);
                if (lastFound >= 0) OnFind?.Invoke(last.enemies[lastFound].pos);
                return;
            }
            if (dayRifts.Count == 0) return;
            lastFound = NightLeftPlan.Next(dayRifts.Count, lastFound);
            int r = dayRifts[lastFound];
            if (r >= 0 && r < last.rifts.Count) OnFind?.Invoke(last.rifts[r].pos);
        }

        // Every frame. top: how far down the strip reaches; tonight: the coming night's kinds and its side words (by day).
        public void Refresh(UiState s, float top, List<(string kind, int count)> tonight, string tonightSides, List<int> tonightRifts, string phaseNews = null)
        {
            last = s;
            bool playing = s.result == UiRunResult.Playing && s.endlessPerMinute <= 0f && !s.rangeMap;   // no wave panel on the Range
            bool night = s.clock.phase == UiPhase.Night;
            bool dayAttack = !night && NightLeftPlan.DayShows(s.dayAttackLeft, s.toCome);
            var m = WavePlan.Of(playing, s.tutorial.active, night, dayAttack, tonight != null && tonight.Count > 0);
            if (m != mode) lastFound = -1;
            mode = m;
            bool show = m != WavePlan.Mode.Hidden;
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) return;
            root.anchoredPosition = new Vector2(0, -top - 4);
            List<(string kind, int count)> list;
            dayRifts.Clear();
            int left = 0;
            if (m == WavePlan.Mode.Fight)
            {
                left = NightLeftPlan.Left(s.nightEnemiesLeft, s.enemyCount);
                aliveKinds.Clear();
                for (int i = 0; i < s.enemyCount; i++) aliveKinds.Add(s.enemies[i].kind);
                list = NightLeftPlan.Kinds(aliveKinds, NightLeftPlan.ByKind(s.toCome));
                peak = WavePlan.Peak(peak, left, peakDay != s.clock.day);
                peakDay = s.clock.day;
                title.text = WavePlan.Title(m, SeasonWords.NightName(s.clock.day));
                words.text = Mathf.Max(0, left) + " left";
            }
            else if (m == WavePlan.Mode.DayAttack)
            {
                list = NightLeftPlan.Kinds(NoneAlive, NightLeftPlan.ByKind(s.toCome));   // by day the map's enemies include camp guards
                title.text = WavePlan.DayTitle(s.clock.day, MiniJson.Str(MiniJson.Obj(ContentData.Words, "day_wave"), "displayName"));
                string dw = NightLeftPlan.DayWords(s.dayAttackLeft, s.toCome, r => r >= 0 && r < s.rifts.Count ? CompassPlan.SideWord(s.rifts[r].side) ?? CompassPlan.Side(s.hearthfire.pos.x, s.hearthfire.pos.y, s.rifts[r].pos.x, s.rifts[r].pos.y) : null);
                words.text = dw.StartsWith("Day attack: ") ? dw.Substring(12) : dw;
                dayRifts.AddRange(NightLeftPlan.Rifts(s.toCome));
            }
            else
            {
                list = tonight;
                int n = 0; foreach (var k in tonight) n += k.count;
                title.text = WavePlan.Title(m, null);
                words.text = n + " coming" + (string.IsNullOrEmpty(tonightSides) ? "" : ", " + tonightSides);
                if (tonightRifts != null) dayRifts.AddRange(tonightRifts);
            }
            // Folded: the title and its words on one slim line. Open: the phase news, the kinds, Find and the bar under it.
            foldText.text = folded ? "+" : "-";
            bool news = !folded && !string.IsNullOrEmpty(phaseNews);
            phase.gameObject.SetActive(news);
            if (news) phase.text = phaseNews;
            float tilesY = news ? -54f : -38f;
            root.sizeDelta = new Vector2(W, folded ? 40f : H + (news ? 18f : 0f));
            // The words follow the title on its line.
            words.rectTransform.offsetMin = new Vector2(18 + title.preferredWidth + 12f, words.rectTransform.offsetMin.y);
            names.Clear();
            for (int i = 0; i < tiles.Count; i++)
            {
                bool on = !folded && list != null && i < list.Count;
                tiles[i].rect.anchoredPosition = new Vector2(tiles[i].rect.anchoredPosition.x, tilesY);
                tiles[i].rect.gameObject.SetActive(on);
                if (!on) continue;
                var k = list[i];
                UiIcons.Apply(tiles[i].pic, UiIcons.Group.Enemies, k.kind, catalog.EnemyColor(k.kind));
                UiLook.Badge(tiles[i], k.count.ToString());
                tiles[i].ring.enabled = catalog.IsBoss(k.kind);   // a boss framed in gold
                names.Add(k.count + " " + catalog.EnemyName(k.kind) + (catalog.IsBoss(k.kind) ? " (boss)" : ""));
            }
            find.gameObject.SetActive(!folded && (m == WavePlan.Mode.Fight ? NightLeftPlan.Few(left) && s.enemyCount > 0 : dayRifts.Count > 0));
            find.GetComponent<RectTransform>().anchoredPosition = new Vector2(-16, tilesY - 4f);
            bool fight = m == WavePlan.Mode.Fight && !folded;
            barBack.gameObject.SetActive(fight);
            if (fight) barFill.rectTransform.anchorMax = new Vector2(WavePlan.Drain(left, peak), 1);
            bool cap = fight && NightLeftPlan.CapBar(s.nightCapSecondsLeft);
            capTrack.gameObject.SetActive(cap);
            if (cap) { capFill.rectTransform.anchorMax = new Vector2(NightLeftPlan.CapFill(s.nightCapSecondsLeft), 1); capFill.rectTransform.sizeDelta = Vector2.zero; }
        }
    }
}
