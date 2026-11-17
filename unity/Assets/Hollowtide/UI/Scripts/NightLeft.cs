using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // At night, under the strip: "Enemies left: N" and the kinds as pictures with counts; with 5 or fewer left a Find button
    // walks the camera to the next one (the minimap marks them too); in the last minute before the cap a thin bar runs out.
    public class NightLeft
    {
        const int MaxKinds = 5;
        readonly UiCatalog catalog;
        readonly RectTransform root, capTrack;
        readonly Text words;
        readonly Image capFill;
        readonly Button find;
        readonly List<(Image icon, Text count)> kinds = new List<(Image, Text)>();
        readonly List<string> aliveKinds = new List<string>();
        int lastFound = -1;
        public System.Action<Vector2> OnFind;
        public bool Showing => root.gameObject.activeSelf;
        public string Words => Showing ? words.text : null;   // shots

        public NightLeft(Transform canvas, UiCatalog catalog)
        {
            this.catalog = catalog;
            var plate = UiKit.Framed("NightLeft", canvas, UiKit.Panel);
            root = plate.rectTransform;
            root.Place(new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0.5f, 1), new Vector2(0, -60), new Vector2(520, 36));
            words = UiKit.Label("words", root, "", 15, UiKit.Text, TextAnchor.MiddleLeft, true);
            words.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(140, 28));
            for (int i = 0; i < MaxKinds; i++)
            {
                var icon = UiKit.Image("kind", root, Color.white);
                icon.raycastTarget = true;
                icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(154 + i * 58, 0), new Vector2(26, 26));
                var count = UiKit.Label("count", root, "", 13, UiKit.Text, TextAnchor.MiddleLeft, true);
                count.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(154 + i * 58 + 28, 0), new Vector2(30, 24));
                int slot = i;
                UiKit.AddTip(icon.gameObject, () => slot < names.Count ? names[slot] : "");
                kinds.Add((icon, count));
            }
            find = UiKit.Button("find enemy", root, "Find", 13, FindNext);
            find.GetComponent<RectTransform>().Place(new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(1, 0.5f), new Vector2(-6, 0), new Vector2(56, 26));
            UiKit.AddTip(find.gameObject, () => "Find: the camera goes to the next enemy left, one per click");
            capTrack = UiKit.Image("cap", root, new Color(0.2f, 0.16f, 0.12f, 1f)).rectTransform;
            capTrack.Place(new Vector2(0, 0), new Vector2(1, 0), new Vector2(0.5f, 1), new Vector2(0, -2), new Vector2(-12, 5));
            capFill = UiKit.Image("left", capTrack, UiKit.Flame);
            capFill.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), Vector2.zero, Vector2.zero);
            UiKit.AddTip(capTrack.gameObject, () => "The night ends here even if some are left");
            root.gameObject.SetActive(false);
        }

        readonly List<string> names = new List<string>();
        UiState last;

        void FindNext()
        {
            if (last == null || last.enemyCount <= 0) return;
            lastFound = NightLeftPlan.Next(last.enemyCount, lastFound);
            if (lastFound >= 0) OnFind?.Invoke(last.enemies[lastFound].pos);
        }

        // Every frame; top: how far down the strip and its lines reach, in the canvas' units.
        public void Refresh(UiState s, float top)
        {
            last = s;
            bool night = s.clock.phase == UiPhase.Night && s.result == UiRunResult.Playing && s.endlessPerMinute <= 0f;
            int left = NightLeftPlan.Left(s.nightEnemiesLeft, s.enemyCount);
            bool show = night && (left > 0 || s.nightEnemiesLeft >= 0);
            if (root.gameObject.activeSelf != show) root.gameObject.SetActive(show);
            if (!show) { lastFound = -1; return; }
            root.anchoredPosition = new Vector2(0, -top - 4);
            words.text = NightLeftPlan.Words(left);
            aliveKinds.Clear();
            for (int i = 0; i < s.enemyCount; i++) aliveKinds.Add(s.enemies[i].kind);
            var list = NightLeftPlan.Kinds(aliveKinds, s.nightToCome);
            names.Clear();
            for (int i = 0; i < kinds.Count; i++)
            {
                bool on = i < list.Count;
                kinds[i].icon.enabled = on; kinds[i].count.enabled = on;
                if (!on) continue;
                UiIcons.Apply(kinds[i].icon, UiIcons.Group.Enemies, list[i].kind, catalog.EnemyColor(list[i].kind));
                kinds[i].count.text = list[i].count.ToString();
                var nm = catalog.EnemyName(list[i].kind);
                names.Add(list[i].count + " " + nm);
            }
            find.gameObject.SetActive(NightLeftPlan.Few(left) && s.enemyCount > 0);
            bool cap = NightLeftPlan.CapBar(s.nightCapSecondsLeft);
            capTrack.gameObject.SetActive(cap);
            if (cap) { capFill.rectTransform.anchorMax = new Vector2(NightLeftPlan.CapFill(s.nightCapSecondsLeft), 1); capFill.rectTransform.sizeDelta = Vector2.zero; }
        }
    }
}
