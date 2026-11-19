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
        readonly Dictionary<string, Vector2> alertWordsAt = new Dictionary<string, Vector2>();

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
            if (Game.AttackAlertOn) { var p = Newest(s.attackPings); alertsNow.Add(("attack", p != null ? p.Value.pos : s.hearthfire.pos)); }
            if (Game.MarchAlertOn)
            {
                var p = Newest(s.spottedPings);
                alertsNow.Add(("march", s.holder != null ? s.holder.pos : p != null ? p.Value.pos : s.hearthfire.pos));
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
            if (kind == "attack") { var p = Newest(s.attackPings); return p != null ? p.Value.kind : null; }
            if (kind == "march") { var p = Newest(s.spottedPings); return p != null && p.Value.kind != null ? Catalog.EnemyName(p.Value.kind) : null; }
            return null;
        }

        // The name of our building nearest an alert's place (the bats' target), or null.
        string BuildingNameAt(UiState s, Vector2 at)
        {
            UiBuilding best = null; float bd = 9f;   // within 3 m
            foreach (var b in s.buildings)
            {
                if (b.wrecked) continue;
                float d = (b.pos - at).sqrMagnitude;
                if (d < bd) { bd = d; best = b; }
            }
            if (best == null) return null;
            var row = Catalog.Row(best.kind);
            return row != null && !string.IsNullOrEmpty(row.label) ? row.label : best.kind.Replace('_', ' ');
        }

        string AlertText(UiState s, string kind, Vector2 at)
        {
            if (kind == "bats") return AlertPlan.Bats(BuildingNameAt(s, at), ContentData.AlertLine("bats"));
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
            if (input.home && alertsNow.Count > 0) OnMinimapGo?.Invoke(alertsNow[0].at);
            else if (input.home && s.holder != null) OnMinimapGo?.Invoke(s.holder.pos);
            // Words held while on, dropped when the alert turns off.
            var gone = new List<string>();
            foreach (var k in alertWords.Keys) if (!alertsNow.Exists(a => a.kind == k)) gone.Add(k);
            foreach (var k in gone) { alertWords.Remove(k); alertWordsAt.Remove(k); }
            foreach (var a in alertsNow)
                if (!alertWords.ContainsKey(a.kind) || (alertWordsAt.TryGetValue(a.kind, out var was) && (was - a.at).sqrMagnitude > 1f))
                {
                    alertWords[a.kind] = AlertText(s, a.kind, a.at);
                    alertWordsAt[a.kind] = a.at;
                }
            minimap.Marks = alertsNow;
            bool shown = minimap.Root.gameObject.activeSelf && s.result == UiRunResult.Playing;
            alerts.Refresh(shown ? alertsNow : null, alertWords, minimap.Root);
        }

        // For the screenshot log.
        public string AlertWords => alerts != null ? alerts.Words : "";
    }

    // The chips stacked above the minimap, the first alert lowest: red for an attack, amber for the rest.
    public class AlertChips
    {
        readonly Transform parent;
        readonly List<(RectTransform root, Text text, Image back)> chips = new List<(RectTransform, Text, Image)>();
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
                var rt = b.GetComponent<RectTransform>();
                rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 0);
                b.gameObject.SetActive(false);
                chips.Add((rt, text, b.GetComponent<Image>()));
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
                back.color = AlertPlan.IsRed(a.kind) ? new Color(0.55f, 0.08f, 0.06f, 0.95f) : new Color(0.5f, 0.32f, 0.05f, 0.95f);
                // A slow blink so it catches the eye without shouting.
                float alpha = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
                text.text = (words.TryGetValue(a.kind, out var w) ? w : a.kind) + "  (Home)";
                text.color = new Color(1f, 1f, 1f, alpha);
                rt.sizeDelta = new Vector2(text.preferredWidth + 20f, 26f);
                rt.anchoredPosition = new Vector2(minimap.anchoredPosition.x, y);
                y += 30f;
            }
        }
    }
}
