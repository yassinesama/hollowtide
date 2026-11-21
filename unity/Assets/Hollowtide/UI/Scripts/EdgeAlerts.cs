using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // Something of his hit where the camera does not look (17 Nov, Yassine: "We should have better alert when another wall is
    // attacked and the player didn't pay attention ... the south wall is under attack"): an arrow on the screen's edge pointing
    // there, with a picture of what is hit; red and bigger when a wall is about to fall. The words (what, which side by
    // compass from the main base) in its tooltip; a click jumps the camera there, as the Home key does for the newest alert.
    // One arrow per attacked place: the game pings a place at most once per 20 m every 15 s, and a ping shows 8 s.
    public partial class HollowtideUI
    {
        EdgeArrows edgeArrows;
        readonly HashSet<long> edgeHeard = new HashSet<long>();
        readonly HashSet<long> edgeNow = new HashSet<long>();

        void EdgeAlertsFrame(UiState s)
        {
            if (edgeArrows == null) { edgeArrows = new EdgeArrows(safeRoot); edgeArrows.OnClick = p => OnMinimapGo?.Invoke(p); }
            var cam = Cam;
            edgeArrows.Begin();
            edgeNow.Clear();
            if (cam != null && s.result == UiRunResult.Playing && !s.rangeMap)   // the Range's lanes are always busy: no edge arrows
            {
                foreach (var p in s.attackPings)
                {
                    if (p.age >= AlertPlan.AttackSeconds) continue;
                    var q = cam.WorldToScreenPoint(Ghost.Ground(p.pos, 0.5f));
                    bool behind = q.z <= 0;
                    if (CompassPlan.OnScreen(q.x, q.y, behind, Screen.width, Screen.height)) continue;
                    var (what, pic, breach) = HitThing(s, p);
                    string side = CompassPlan.Side(s.hearthfire.pos.x, s.hearthfire.pos.y, p.pos.x, p.pos.y);
                    var (ex, ey) = CompassPlan.EdgeSpot(q.x, q.y, behind, Screen.width, Screen.height, 46f);
                    float cx = Screen.width / 2f, cy = Screen.height / 2f;
                    float angle = Mathf.Atan2(ey - cy, ex - cx) * Mathf.Rad2Deg;
                    edgeArrows.Add(new Vector2(ex, ey), angle, pic, breach, CompassPlan.AttackWords(what, side, breach), p.pos);
                    long key = ((long)Mathf.FloorToInt(p.pos.x / 20f) << 32) ^ (uint)Mathf.FloorToInt(p.pos.y / 20f);
                    edgeNow.Add(key);
                    if (edgeHeard.Add(key)) Sound(breach ? "alert_breach" : "alert_edge", p.pos);   // once per place while it goes on
                }
            }
            edgeHeard.IntersectWith(edgeNow);   // a place quiet for 8 s rings again next time
            edgeArrows.End();
        }

        // What was hit near the ping: the nearest wall piece or building of his, its picture, and a breach when a wall is low.
        (string what, (UiIcons.Group, string) pic, bool breach) HitThing(UiState s, UiPing p)
        {
            UiWall wall = null; float wd = 9f;
            foreach (var w in s.walls) { float d = (((w.from + w.to) / 2f) - p.pos).sqrMagnitude; if (d < wd) { wd = d; wall = w; } }
            if (p.kind == UiPing.Wall && wall != null)
                return (Catalog.Row(wall.kind)?.label?.ToLower() ?? "wall", (UiIcons.Group.Buildings, wall.kind), CompassPlan.Breach(wall.hp, wall.maxHp));
            UiBuilding b = null; float bd = 16f;
            foreach (var x in s.buildings) { float d = (x.pos - p.pos).sqrMagnitude; if (d < bd) { bd = d; b = x; } }
            if (b != null) return (Catalog.Row(b.kind)?.label?.ToLower() ?? b.kind.Replace('_', ' '), (UiIcons.Group.Buildings, b.kind), false);
            if (p.kind == UiPing.Unit) return ("unit", (UiIcons.Group.Units, ContentData.Picture("hurtUnit")), false);
            // No thing found near it: the belt's picture when the ping names the belt, else the bar's first wall.
            bool belt = p.kind != null && p.kind == Catalog.PlainBelt?.kind;
            return (p.kind ?? "something", (UiIcons.Group.Buildings, belt ? p.kind : Catalog.FirstWall?.kind), false);
        }

        public string EdgeAlertWords => edgeArrows != null ? edgeArrows.Words : "";   // shots
    }

    public class EdgeArrows
    {
        readonly Transform parent;
        readonly List<(RectTransform root, RectTransform turn, Image[] strokes, Image pic, Image plate)> pool = new List<(RectTransform, RectTransform, Image[], Image, Image)>();
        readonly List<(Vector2 at, string words)> shown = new List<(Vector2, string)>();
        int used;
        public System.Action<Vector2> OnClick;
        public string Words { get { var sb = new System.Text.StringBuilder(); for (int i = 0; i < used; i++) sb.Append(i > 0 ? " | " : "").Append(shown[i].words); return sb.ToString(); } }

        public EdgeArrows(Transform parent) { this.parent = parent; }

        public void Begin() { used = 0; }

        public void Add(Vector2 screen, float angle, (UiIcons.Group g, string kind) pic, bool breach, string words, Vector2 place)
        {
            if (used >= pool.Count) Make();
            var a = pool[used];
            if (shown.Count <= used) shown.Add((place, words)); else shown[used] = (place, words);
            used++;
            if (!a.root.gameObject.activeSelf) a.root.gameObject.SetActive(true);
            a.root.SetAsLastSibling();
            float pulse = 1f + (breach ? 0.22f : 0.1f) * Mathf.Sin(Time.unscaledTime * (breach ? 10f : 5f));
            a.root.position = screen;
            a.root.localScale = Vector3.one * pulse * (breach ? 1.3f : 1f);
            a.turn.localRotation = Quaternion.Euler(0, 0, angle);
            var col = breach ? new Color(1f, 0.2f, 0.15f) : new Color(1f, 0.45f, 0.25f);
            foreach (var st in a.strokes) st.color = col;
            a.plate.color = breach ? new Color(0.55f, 0.06f, 0.05f, 0.95f) : new Color(0.3f, 0.08f, 0.06f, 0.92f);
            UiIcons.Apply(a.pic, pic.g, pic.kind, col);
        }

        void Make()
        {
            int index = pool.Count;
            var root = UiKit.Rect("edge alert", parent);
            root.sizeDelta = new Vector2(44, 44);
            var plate = UiKit.Image("plate", root, Color.black, UiKit.Circle);
            plate.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(40, 40));
            plate.raycastTarget = true;
            var pic = UiKit.Image("pic", root, Color.white);
            pic.raycastTarget = false;
            pic.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(28, 28));
            // The point: two short bars making a ">" just outside the plate, turned toward the place.
            var turn = UiKit.Rect("turn", root);
            turn.sizeDelta = Vector2.zero;
            var strokes = new Image[2];
            for (int i = 0; i < 2; i++)
            {
                var bar = UiKit.Image("point", turn, Color.white);
                bar.raycastTarget = false;
                bar.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(34, 0), new Vector2(16, 6));
                bar.rectTransform.localRotation = Quaternion.Euler(0, 0, i == 0 ? 40 : -40);
                bar.gameObject.AddComponent<Outline>().effectColor = new Color(0, 0, 0, 0.9f);
                strokes[i] = bar;
            }
            var button = plate.gameObject.AddComponent<Button>();
            button.targetGraphic = plate;
            button.onClick.AddListener(() => { if (index < used) OnClick?.Invoke(shown[index].at); });
            UiKit.AddTip(plate.gameObject, () => index < used ? shown[index].words + ". Click to go there" : null);
            root.gameObject.SetActive(false);
            pool.Add((root, turn, strokes, pic, plate));
        }

        public void End() { for (int i = used; i < pool.Count; i++) if (pool[i].root.gameObject.activeSelf) pool[i].root.gameObject.SetActive(false); }
    }
}
