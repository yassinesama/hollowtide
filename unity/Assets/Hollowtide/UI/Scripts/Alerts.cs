using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // Under attack and enemy spotted (10 Nov): the world rings a ping (UiState.attackPings, 8 s;
    // spottedPings, 5 s), the minimap draws a growing ring there, a small chip above the minimap
    // says it, and a click on the chip, on the ring, or the Home key jumps the camera there.
    public partial class HollowtideUI
    {
        AlertChips alerts;
        readonly List<float> ageScratch = new List<float>();

        // The newest ping of a list still showing, or null.
        UiPing? Newest(List<UiPing> pings, float keep)
        {
            ageScratch.Clear();
            foreach (var p in pings) ageScratch.Add(p.age);
            int i = AlertPlan.Latest(ageScratch, keep);
            return i < 0 ? (UiPing?)null : pings[i];
        }

        // The last alert: an attack first, else a sighting.
        public Vector2? LastAlert(UiState s)
        {
            var a = Newest(s.attackPings, AlertPlan.AttackSeconds);
            if (a != null) return a.Value.pos;
            if (s.holder != null) return s.holder.pos;   // the necromancer holding the night (10 Nov)
            var e = Newest(s.spottedPings, AlertPlan.SpottedSeconds);
            return e != null ? e.Value.pos : (Vector2?)null;
        }

        void AlertsFrame(UiState s, UiInput input)
        {
            if (alerts == null)
            {
                alerts = new AlertChips(safeRoot);
                alerts.OnAttack = () => { var a = Newest(Game.State.attackPings, AlertPlan.AttackSeconds); if (a != null) OnMinimapGo?.Invoke(a.Value.pos); };
                alerts.OnSpotted = () => { var e = Newest(Game.State.spottedPings, AlertPlan.SpottedSeconds); if (e != null) OnMinimapGo?.Invoke(e.Value.pos); };
            }
            if (input.home) { var at = LastAlert(s); if (at != null) OnMinimapGo?.Invoke(at.Value); }
            var attack = Newest(s.attackPings, AlertPlan.AttackSeconds);
            var spotted = Newest(s.spottedPings, AlertPlan.SpottedSeconds);
            string attackWords = attack != null ? AlertPlan.UnderAttack(attack.Value.kind) : null;
            string spottedWords = spotted != null ? AlertPlan.Spotted(spotted.Value.kind != null ? Catalog.EnemyName(spotted.Value.kind) : null) : null;
            bool shown = minimap.Root.gameObject.activeSelf && s.result == UiRunResult.Playing;
            alerts.Refresh(shown ? attackWords : null, shown ? spottedWords : null, minimap.Root);
        }

        // For the screenshot log.
        public string AlertWords => alerts != null ? alerts.Words : "";
    }

    // Two small chips stacked above the minimap: red "Under attack", amber "Runners spotted".
    public class AlertChips
    {
        readonly RectTransform attackRoot, spottedRoot;
        readonly Text attackText, spottedText;
        public System.Action OnAttack, OnSpotted;
        public string Words => (attackRoot.gameObject.activeSelf ? attackText.text : "") + (spottedRoot.gameObject.activeSelf ? " | " + spottedText.text : "");

        public AlertChips(Transform parent)
        {
            attackRoot = Chip(parent, "alert attack", new Color(0.55f, 0.08f, 0.06f, 0.95f), () => OnAttack?.Invoke(), out attackText);
            spottedRoot = Chip(parent, "alert spotted", new Color(0.5f, 0.32f, 0.05f, 0.95f), () => OnSpotted?.Invoke(), out spottedText);
        }

        static RectTransform Chip(Transform parent, string name, Color back, System.Action click, out Text text)
        {
            var b = UiKit.Button(name, parent, "", 14, click);
            b.GetComponent<Image>().color = back;
            text = b.GetComponentInChildren<Text>();
            text.color = Color.white;
            var rt = b.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 0);
            b.gameObject.SetActive(false);
            return rt;
        }

        // Above the minimap's top edge, right aligned with it; the attack chip lowest.
        public void Refresh(string attack, string spotted, RectTransform minimap)
        {
            float y = minimap.anchoredPosition.y + minimap.sizeDelta.y + 6f;
            Place(attackRoot, attackText, attack, minimap.anchoredPosition.x, ref y);
            Place(spottedRoot, spottedText, spotted, minimap.anchoredPosition.x, ref y);
        }

        static void Place(RectTransform rt, Text text, string words, float x, ref float y)
        {
            bool on = words != null;
            if (rt.gameObject.activeSelf != on) rt.gameObject.SetActive(on);
            if (!on) return;
            // A slow blink so it catches the eye without shouting.
            float a = 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f);
            text.text = words + "  (Home)";
            text.color = new Color(1f, 1f, 1f, a);
            rt.sizeDelta = new Vector2(text.preferredWidth + 20f, 26f);
            rt.anchoredPosition = new Vector2(x, y);
            rt.SetAsLastSibling();
            y += 30f;
        }
    }
}
