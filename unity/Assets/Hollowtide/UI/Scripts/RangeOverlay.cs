using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The Range (19 Nov, Yassine: a test map, lanes of one monster kind each, he builds without limit): a tag at each lane's west
    // end (the kind's picture and name, its last 20 s damage and kills from all towers; a click or Shift+1 to 9 sends the camera
    // there), a small number over each tower with its last 20 s damage, and a Reset counters button. The card look throughout.
    public class RangeOverlay
    {
        readonly RectTransform layer;
        readonly UiCatalog catalog;
        readonly List<(Image back, UiLook.Tile pic, Text words)> tags = new List<(Image, UiLook.Tile, Text)>();
        readonly List<Text> numbers = new List<Text>();
        readonly Button reset;
        public System.Action<int> OnLane;           // the camera to lane i (IUiGame.FocusLane)
        public System.Action<UiCommand> Send;
        public int TagsShown { get; private set; }  // shots
        public int NumbersShown { get; private set; }

        public RangeOverlay(Transform parent, UiCatalog catalog)
        {
            this.catalog = catalog;
            layer = UiKit.Rect("RangeOverlay", parent).Fill();
            layer.SetSiblingIndex(1);   // under every panel
            reset = UiKit.Button("range reset", parent, "Reset counters", 14, () => Send?.Invoke(new ResetTowerCounters { id = 0 }));
            reset.GetComponent<RectTransform>().Place(new Vector2(0, 1), new Vector2(0, 1), new Vector2(0, 1), new Vector2(110, -60), new Vector2(150, 30));
            UiKit.AddTip(reset.gameObject, () => "Every tower's and lane's counts start again from 0");
            UiLook.Fonts(reset.transform);
            reset.gameObject.SetActive(false);
            layer.gameObject.SetActive(false);
        }

        static string Name(string kind)
        {
            var e = ContentData.Enemy(kind);
            string n = e != null ? MiniJson.Str(e, "displayName") : null;
            return !string.IsNullOrEmpty(n) ? n : (kind ?? "?").Replace('_', ' ');
        }

        public void Refresh(UiState s, Camera cam, float top)
        {
            bool on = s.rangeMap && cam != null;
            if (layer.gameObject.activeSelf != on) layer.gameObject.SetActive(on);
            if (reset.gameObject.activeSelf != on) reset.gameObject.SetActive(on);
            TagsShown = 0; NumbersShown = 0;
            if (!on) return;
            reset.GetComponent<RectTransform>().anchoredPosition = new Vector2(110, -top - 8f);

            // Shift+1 to 9: lane 1 to 9 (the plain numbers are the bar's).
            if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                for (int i = 0; i < 9 && i < s.lanes.Count; i++) if (Input.GetKeyDown(KeyCode.Alpha1 + i)) OnLane?.Invoke(i);

            // A tag a lane, at its west end.
            for (int i = 0; i < s.lanes.Count; i++)
            {
                var lane = s.lanes[i];
                var q = cam.WorldToScreenPoint(Ghost.Ground(lane.from, 1.5f));
                if (i == tags.Count) tags.Add(MakeTag(i));
                var (back, pic, words) = tags[i];
                bool vis = q.z > 0;
                if (back.gameObject.activeSelf != vis) back.gameObject.SetActive(vis);
                if (!vis) continue;
                TagsShown++;
                back.rectTransform.position = new Vector2(q.x, q.y);
                UiIcons.Apply(pic.pic, UiIcons.Group.Enemies, lane.kind, Color.white);
                var lc = s.laneCounts.Find(x => x.lane == i);
                // "Bone hound A" (content's ids <kind>_<A|B|C>, 51 lanes): the shortcut only for the first nine.
                string letter = lane.id != null && lane.id.Length > 2 && lane.id[lane.id.Length - 2] == '_' ? " " + lane.id.Substring(lane.id.Length - 1) : "";
                string n = (i < 9 ? "Shift+" + (i + 1) + "  " : "") + Name(lane.kind) + letter;
                words.text = lc != null ? n + "\n" + Mathf.RoundToInt(lc.damage20) + " damage, " + lc.kills20 + " killed in 20 s  (all: " + Mathf.RoundToInt(lc.damage) + ", " + lc.kills + ")" + (lc.left > 0 ? "\n<color=#" + ColorUtility.ToHtmlStringRGB(UiKit.Bad) + ">" + lc.left + " got away</color>" : "") : n;
                back.rectTransform.sizeDelta = new Vector2(Mathf.Max(150f, words.preferredWidth + 56f), lc != null && lc.left > 0 ? 58f : 44f);
            }
            for (int i = s.lanes.Count; i < tags.Count; i++) if (tags[i].back.gameObject.activeSelf) tags[i].back.gameObject.SetActive(false);

            // A number over each tower: its last 20 s damage, all kinds summed.
            int used = 0;
            foreach (var b in s.buildings)
            {
                float d20 = 0f; bool any = false;
                foreach (var c in s.towerCounts) if (c.tower == b.id) { d20 += c.damage20; any = true; }
                if (!any) continue;
                var q = cam.WorldToScreenPoint(Ghost.Ground(b.pos, 4.5f));
                if (q.z <= 0) continue;
                if (used == numbers.Count)
                {
                    var t = UiLook.Label("dps", layer, "", 15, UiKit.Gold, TextAnchor.MiddleCenter, true);
                    t.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
                    t.rectTransform.sizeDelta = new Vector2(90, 22);
                    numbers.Add(t);
                }
                var label = numbers[used++];
                if (!label.gameObject.activeSelf) label.gameObject.SetActive(true);
                label.text = Mathf.RoundToInt(d20).ToString();
                label.rectTransform.position = new Vector2(q.x, q.y);
            }
            NumbersShown = used;
            for (int i = used; i < numbers.Count; i++) if (numbers[i].gameObject.activeSelf) numbers[i].gameObject.SetActive(false);
        }

        (Image, UiLook.Tile, Text) MakeTag(int i)
        {
            var back = UiLook.Card("lane " + i, layer, true);
            back.rectTransform.pivot = new Vector2(1f, 0.5f);   // ends at the lane's west end, so it sits outside the lane
            var btn = back.gameObject.AddComponent<Button>();
            btn.targetGraphic = back;
            int lane = i;
            btn.onClick.AddListener(() => OnLane?.Invoke(lane));
            var pic = UiLook.MakeTile(back.rectTransform, 30f);
            pic.rect.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(10, 0), new Vector2(30, 30));
            var words = UiLook.Label("words", back.rectTransform, "", 12, UiKit.Text, TextAnchor.MiddleLeft);
            words.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(46, 0), new Vector2(-52, 0));
            return (back, pic, words);
        }
    }
}
