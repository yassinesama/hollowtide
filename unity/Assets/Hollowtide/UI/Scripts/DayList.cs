using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The first day's checklist (19 Nov, Yassine via design): in the plain game, where the quest log sits in a guided one. Each row
    // ticks itself when the game says it is done, a row may carry the game's "why not yet" in plain words, "-" folds it to its
    // title. The game lists the rows (IUiGame.DayChecklist) from the start to the first dusk, then the one level up row after
    // night 1; words come from content's words.json "checklist".
    public class DayList
    {
        const float Width = 380f, RowGap = 4f;
        const string FoldKey = "hollowtide.ui.dayListFolded";
        readonly RectTransform root;
        readonly Text title, foldText;
        readonly List<(Text tick, Text line, Text why)> rows = new List<(Text, Text, Text)>();
        bool folded;
        public int Shown { get; private set; }   // shots: rows on show
        public string Words { get; private set; } = "";   // shots

        public DayList(Transform parent)
        {
            var frame = UiKit.Framed("DayList", parent, UiKit.Panel);
            root = frame.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -60), new Vector2(Width, 80));
            title = UiKit.Label("title", root, "", 15, UiKit.Gold, TextAnchor.MiddleLeft, true);
            title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(12, -6), new Vector2(-44, 22));
            var fold = UiKit.Button("daylist fold", root, "-", 15, () => { folded = !folded; try { PlayerPrefs.SetInt(FoldKey, folded ? 1 : 0); PlayerPrefs.Save(); } catch { } });
            fold.GetComponent<RectTransform>().Place(new Vector2(1, 1), new Vector2(1, 1), new Vector2(1, 1), new Vector2(-8, -6), new Vector2(24, 22));
            foldText = fold.GetComponentInChildren<Text>();
            UiKit.AddTip(fold.gameObject, () => folded ? "Show the list" : "Fold the list to one line");
            try { folded = PlayerPrefs.GetInt(FoldKey, 0) == 1; } catch { folded = false; }
            root.gameObject.SetActive(false);
        }

        (Text tick, Text line, Text why) Row(int i)
        {
            while (rows.Count <= i)
            {
                var tick = UiKit.Label("tick", root, "", 15, UiKit.Good, TextAnchor.UpperCenter, true);
                var line = UiKit.Label("line", root, "", 14, UiKit.Text, TextAnchor.UpperLeft);
                line.horizontalOverflow = HorizontalWrapMode.Wrap; line.verticalOverflow = VerticalWrapMode.Overflow;
                var why = UiKit.Label("why", root, "", 12, UiKit.Flame, TextAnchor.UpperLeft);
                why.horizontalOverflow = HorizontalWrapMode.Wrap; why.verticalOverflow = VerticalWrapMode.Overflow;
                rows.Add((tick, line, why));
            }
            return rows[i];
        }

        // list: the game's rows, null or empty hides it. hidden: the quest log holds the corner (a guided game) or the run is over.
        public void Refresh(IReadOnlyList<UiCheck> list, bool hidden, float cover, float left, System.Func<string, int> pile, UiCatalog catalog)
        {
            if (hidden || list == null || list.Count == 0) { if (root.gameObject.activeSelf) root.gameObject.SetActive(false); Shown = 0; Words = ""; return; }
            root.gameObject.SetActive(true);
            root.anchoredPosition = new Vector2(left, -(cover + 8f));
            title.text = ContentData.ChecklistLine("title") ?? "First day";
            foldText.text = folded ? "+" : "-";
            float y = 32f;
            int n = 0, shown = 0;
            var words = new System.Text.StringBuilder();
            for (int i = 0; i < Mathf.Max(list.Count, rows.Count); i++)
            {
                bool on = !folded && i < list.Count;
                if (i >= list.Count && i >= rows.Count) break;
                var (tick, line, why) = Row(i);
                tick.gameObject.SetActive(on); line.gameObject.SetActive(on); why.gameObject.SetActive(false);
                if (!on) continue;
                var c = list[i];
                if (c.ticks) n++;
                string text = DayListPlan.Numbered(n, DayListPlan.Line(c.id, ContentData.ChecklistLine(c.id)), c.ticks);
                tick.text = c.done ? "✓" : c.ticks ? "•" : "";
                tick.color = c.done ? UiKit.Good : UiKit.TextDim;
                line.text = text;
                line.color = c.done ? UiKit.TextDim : c.ticks ? UiKit.Text : UiKit.Flame;
                tick.rectTransform.Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(8, -y), new Vector2(20, 20));
                line.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(30, -y), new Vector2(-42, 20));
                float h = Mathf.Max(18f, line.preferredHeight);
                line.rectTransform.sizeDelta = new Vector2(-42, h);
                y += h + RowGap;
                // The game's "why not yet" (a tower too far from the road), else what it still needs (the level up's price).
                string w = !c.done && !string.IsNullOrEmpty(c.why) ? catalog.ReasonText(c.why)
                    : !c.done ? DayListPlan.Needs(c.need, pile, catalog.ItemName) : null;
                if (w != null)
                {
                    why.gameObject.SetActive(true);
                    why.text = w;
                    why.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, 1), new Vector2(30, -y), new Vector2(-42, 18));
                    float wh = Mathf.Max(16f, why.preferredHeight);
                    why.rectTransform.sizeDelta = new Vector2(-42, wh);
                    y += wh + RowGap;
                }
                words.Append(words.Length > 0 ? " | " : "").Append(c.done ? "[x] " : "").Append(text).Append(w != null ? " (" + w + ")" : "");
                shown++;
            }
            root.sizeDelta = new Vector2(Width, folded ? 34f : y + 8f);
            Shown = shown;
            Words = words.ToString();
        }
    }
}
