using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The alert chips above the minimap (audit, 12 Nov: alerts are states). One chip per alert the game says
    // is on (IUiGame.ActiveAlerts, or the AttackAlertOn and MarchAlertOn flags until it lists them), no timer
    // of our own: a chip appears once when its alert turns on, keeps its words while it is on, and goes when
    // it turns off. A click on a chip, or the Home key, jumps the camera to the newest alert's place. The
    // minimap still draws its growing rings from the pings.
    public partial class HollowtideUI
    {
        AlertChips alerts;
        readonly List<float> ageScratch = new List<float>();
        readonly List<(string kind, Vector2 at)> alertsNow = new List<(string kind, Vector2 at)>();
        // Words held per alert kind while it is on, so a chip does not change under the eye.
        readonly Dictionary<string, string> alertWords = new Dictionary<string, string>();

        // The newest ping of a list, however old, or null.
        UiPing? Newest(List<UiPing> pings)
        {
            ageScratch.Clear();
            foreach (var p in pings) ageScratch.Add(p.age);
            int i = AlertPlan.Latest(ageScratch, float.MaxValue);
            return i < 0 ? (UiPing?)null : pings[i];
        }

        // The alerts on now: the game's list, else built from its two flags and the newest pings.
        void ReadAlerts(UiState s)
        {
            alertsNow.Clear();
            if (Game == null) return;
            var listed = Game.ActiveAlerts;
            if (listed != null) { foreach (var a in listed) alertsNow.Add(a); return; }
            if (Game.AttackAlertOn) { var p = Newest(s.attackPings); alertsNow.Add((AlertPlan.AttackAlert, p != null ? p.Value.pos : s.hearthfire.pos)); }
            if (Game.MarchAlertOn)
            {
                var p = Newest(s.spottedPings);
                alertsNow.Add((AlertPlan.MarchAlert, s.holder != null ? s.holder.pos : p != null ? p.Value.pos : s.hearthfire.pos));
            }
        }

        // Where the Home key goes: the first alert on (the game lists the attack first), else the holder.
        public Vector2? LastAlert(UiState s)
        {
            ReadAlerts(s);
            if (alertsNow.Count > 0) return alertsNow[0].at;
            if (s.holder != null) return s.holder.pos;   // the necromancer holding the night (10 Nov)
            return null;
        }

        // The detail an alert's words need: what was hit for an attack, the enemy's plural for a march.
        string AlertDetail(UiState s, string kind)
        {
            if (kind == AlertPlan.AttackAlert) { var p = Newest(s.attackPings); return p != null ? p.Value.kind : null; }
            if (kind == AlertPlan.MarchAlert) { var p = Newest(s.spottedPings); return p != null && p.Value.kind != null ? Catalog.EnemyName(p.Value.kind) : null; }
            return null;
        }

        // The boss an alert is about: the game's BossComing, else the nearest boss on the map to the alert.
        string BossKind(UiState s, Vector2 at)
        {
            if (Game != null && !string.IsNullOrEmpty(Game.BossComing)) return Game.BossComing;
            string best = null; float bd = float.MaxValue;
            for (int i = 0; i < s.enemyCount; i++)
            {
                var e = s.enemies[i];
                if (!Catalog.IsBoss(e.kind)) continue;
                float d = (e.pos - at).sqrMagnitude;
                if (d < bd) { bd = d; best = e.kind; }
            }
            return best;
        }

        string AlertText(UiState s, string kind, Vector2 at)
        {
            if (AlertPlan.IsBoss(kind))
            {
                var bk = BossKind(s, at);
                return AlertPlan.Boss(ContentData.AlertLine(kind) ?? ContentData.AlertLine("boss_coming"), bk != null ? BossName(bk) : null);
            }
            if (kind == AlertPlan.AirAlert) return AlertPlan.Air(ContentData.AlertLine(AlertPlan.AirAlert));
            // Any later alert with a line in content's words.json "alerts" shows it (19 Nov: "blood_moon": "Blood moon tonight").
            if (kind != AlertPlan.AttackAlert && kind != AlertPlan.MarchAlert) { var line = ContentData.AlertLine(kind); if (!string.IsNullOrEmpty(line)) return line; }
            return AlertPlan.Words(kind, AlertDetail(s, kind));
        }

        void AlertsFrame(UiState s, UiInput input)
        {
            if (alerts == null)
            {
                alerts = new AlertChips(safeRoot);
                alerts.OnClick = at => OnMinimapGo?.Invoke(at);
            }
            ReadAlerts(s);
            if (s.rangeMap) alertsNow.Clear();   // the Range (19 Nov): the old game's alerts stay silent there
            if (input.home && alertsNow.Count > 0) OnMinimapGo?.Invoke(alertsNow[0].at);
            else if (input.home && s.holder != null) OnMinimapGo?.Invoke(s.holder.pos);
            // Words held while on, dropped when the alert turns off.
            var gone = new List<string>();
            foreach (var k in alertWords.Keys) if (!alertsNow.Exists(a => a.kind == k)) gone.Add(k);
            foreach (var k in gone) alertWords.Remove(k);
            foreach (var a in alertsNow)
                if (!alertWords.ContainsKey(a.kind)) alertWords[a.kind] = AlertText(s, a.kind, a.at);
            minimap.Marks = alertsNow;
            bool shown = minimap.Root.gameObject.activeSelf && s.result == UiRunResult.Playing;
            alerts.Picture = k => AlertPlan.IsBoss(k) ? BossKind(s, alertsNow.Find(x => x.kind == k).at) : null;
            alerts.Catalog = Catalog;
            alerts.Refresh(shown ? alertsNow : null, alertWords, minimap.Root);
        }

        // For the screenshot log.
        public string AlertWords => alerts != null ? alerts.Words : "";

        // The wave panel's line while a boss is coming (19 Nov): the same words as its chip, null when none.
        string BossLine()
        {
            var bk = Game != null && !Game.State.rangeMap ? Game.BossComing : null;
            if (string.IsNullOrEmpty(bk)) return null;
            return AlertPlan.Boss(ContentData.AlertLine("boss_coming"), BossName(bk));
        }

        // One boss, so its one name (content's displayName, "Bone hound"), not the plural the wave lists use.
        string BossName(string kind) => MiniJson.Str(ContentData.Enemy(kind), "displayName") ?? Catalog.EnemyName(kind);
        public string WaveBossLine => BossLine();   // shots
    }

    // The chips stacked above the minimap, the first alert lowest: red for an attack, amber for the rest.
    public class AlertChips
    {
        readonly Transform parent;
        readonly List<(RectTransform root, Text text, Image back)> chips = new List<(RectTransform, Text, Image)>();
        readonly List<Image> pics = new List<Image>();
        public System.Func<string, string> Picture;   // an alert's enemy picture (a boss's), or null
        public UiCatalog Catalog;
        readonly List<Vector2> places = new List<Vector2>();
        public System.Action<Vector2> OnClick;

        public AlertChips(Transform parent) { this.parent = parent; }

        public string Words
        {
            get
            {
                var sb = new System.Text.StringBuilder();
                foreach (var c in chips) if (c.root.gameObject.activeSelf) sb.Append(sb.Length > 0 ? " | " : "").Append(c.text.text);
                return sb.ToString();
            }
        }

        (RectTransform, Text, Image) Chip(int i)
        {
            while (chips.Count <= i)
            {
                int index = chips.Count;
                var b = UiKit.Button("alert " + index, parent, "", 14, () => { if (index < places.Count) OnClick?.Invoke(places[index]); });
                var text = b.GetComponentInChildren<Text>();
                text.color = Color.white;
                text.font = UiLook.Body;
                text.fontStyle = FontStyle.Normal;
                UiLook.Trim(b.GetComponent<RectTransform>(), true);   // the card look (19 Nov)
                var rt = b.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 0);
                b.gameObject.SetActive(false);
                chips.Add((rt, text, b.GetComponent<Image>()));
                var pic = UiKit.Rect("pic", rt).gameObject.AddComponent<Image>();
                pic.raycastTarget = false; pic.preserveAspect = true;
                pic.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(30, 30));
                pic.gameObject.SetActive(false);
                pics.Add(pic);
            }
            return chips[i];
        }

        // Above the minimap's top edge, right aligned with it.
        public void Refresh(List<(string kind, Vector2 at)> on, Dictionary<string, string> words, RectTransform minimap)
        {
            int n = on != null ? on.Count : 0;
            places.Clear();
            float y = minimap.anchoredPosition.y + minimap.sizeDelta.y + 6f;
            for (int i = 0; i < Mathf.Max(n, chips.Count); i++)
            {
                if (i >= n) { if (i < chips.Count && chips[i].root.gameObject.activeSelf) chips[i].root.gameObject.SetActive(false); continue; }
                var (rt, text, back) = Chip(i);
                var a = on[i];
                places.Add(a.at);
                if (!rt.gameObject.activeSelf) { rt.gameObject.SetActive(true); rt.SetAsLastSibling(); }   // pops once, when it turns on
                // A boss: deep purple with a gold word and its picture, taller, so it reads stronger than the rest.
                bool boss = AlertPlan.IsBoss(a.kind);
                back.color = boss ? new Color(0.22f, 0.07f, 0.28f, 0.98f) : AlertPlan.IsRed(a.kind) ? UiLook.WarnInk : new Color(0.28f, 0.19f, 0.05f, 0.98f);   // the card's ink, tinted by kind
                text.font = boss ? UiLook.Display : UiLook.Body;
                string pk = Picture != null ? Picture(a.kind) : null;
                var pic = pics[i];
                pic.gameObject.SetActive(pk != null);
                if (pk != null) UiIcons.Apply(pic, UiIcons.Group.Enemies, pk, Catalog != null ? Catalog.EnemyColor(pk) : Color.white);
                // A slow blink so it catches the eye without shouting.
                float alpha = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
                text.text = (words.TryGetValue(a.kind, out var w) ? w : a.kind) + "  (Home)";
                var gold = UiKit.Gold;
                text.color = boss ? new Color(gold.r, gold.g, gold.b, alpha) : new Color(1f, 1f, 1f, alpha);
                text.fontSize = boss ? 16 : 14;
                float left = pk != null ? 44f : 14f;
                text.rectTransform.offsetMin = new Vector2(left, text.rectTransform.offsetMin.y);
                text.rectTransform.offsetMax = new Vector2(-14f, text.rectTransform.offsetMax.y);
                float h = boss ? 38f : 28f;
                rt.sizeDelta = new Vector2(text.preferredWidth + left + 14f, h);
                rt.anchoredPosition = new Vector2(minimap.anchoredPosition.x, y);
                y += h + 4f;
            }
        }
    }
}
