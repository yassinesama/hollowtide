using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // Little signs over the world: hopper counters on towers and barracks, the pile counter on
    // storehouses, health bars (only when damaged), tonight's wave over outposts at dusk, the loud
    // alarm over a tower with an empty hopper at night, and short floating texts.
    // Everything lives on the one UI canvas, in pools, and is only drawn when its spot is inside
    // the camera picture. No canvas per thing.
    public class WorldOverlay
    {
        const int MaxHealthBars = 300;
        readonly UiCatalog catalog;
        readonly RectTransform layer;
        readonly Canvas canvas;

        class Pool<T> where T : class
        {
            readonly List<T> items = new List<T>();
            readonly System.Func<T> make;
            readonly System.Func<T, GameObject> go;
            int used;
            public Pool(System.Func<T> make, System.Func<T, GameObject> go) { this.make = make; this.go = go; }
            public void Begin() => used = 0;
            public int Used => used;
            public T Take()
            {
                if (used == items.Count) items.Add(make());
                var t = items[used++];
                var g = go(t);
                if (!g.activeSelf) g.SetActive(true);
                return t;
            }
            public void End() { for (int i = used; i < items.Count; i++) { var g = go(items[i]); if (g.activeSelf) g.SetActive(false); } }
            // Hides this frame's labels whose screen box overlaps r (the floating message, 14 Nov).
            public void HideUnder(Rect r)
            {
                for (int i = 0; i < used; i++) { var g = go(items[i]); if (Under(g, r)) g.SetActive(false); }
            }
            public int CountUnder(Rect r)
            {
                int n = 0;
                for (int i = 0; i < items.Count; i++) if (Under(go(items[i]), r)) n++;
                return n;
            }
            // Is this label showing, with its screen box over r?
            readonly Vector3[] corners = new Vector3[4];
            bool Under(GameObject g, Rect r)
            {
                if (!g.activeSelf || !(g.transform is RectTransform rt)) return false;
                rt.GetWorldCorners(corners);
                return new Rect(corners[0].x, corners[0].y, corners[2].x - corners[0].x, corners[2].y - corners[0].y).Overlaps(r);
            }
            public void Each(System.Action<T> f) { for (int i = 0; i < items.Count; i++) f(items[i]); }
        }

        // The floating message's screen box while it shows (HollowtideUI.MessageScreenRect): tags under it are hidden (14 Nov:
        // "Hero lost: press Recall" crossed by a building's tag).
        public Rect? MessageBox;
        // The phase banner's screen box while it shows (Banners.ScreenRect): tags under it are hidden too.
        public Rect? BannerBox;

        // Up to three hoppers side by side: a tower keeps one per ammo kind, a two input building one per input.
        class Counter { public RectTransform rect; public Image icon; public Text text; public Image back; public Image[] icons2 = new Image[2]; public Text[] texts2 = new Text[2]; }
        class Bar { public RectTransform rect; public Image fill; }
        class WaveRow { public RectTransform rect; public Image[] icons = new Image[5], rings = new Image[5]; public Text[] counts = new Text[5], tags = new Text[5]; public Text title; }
        readonly List<UiWaveEntry> ordered = new List<UiWaveEntry>();
        class Alarm { public RectTransform rect; public Image disc; }
        class Floater { public string text; public Vector3 world; public float age; public Color color; }
        class FloatLabel { public RectTransform rect; public Text text; public Image back; }
        // The dark backing of the cursor hints, so a floating word reads over any building.
        static readonly Color FloatBack = new Color(0.08f, 0.06f, 0.05f, 0.88f);

        readonly Pool<Counter> counters;
        readonly Pool<Bar> bars;
        readonly Pool<WaveRow> waves;
        readonly Pool<Alarm> alarms;
        readonly Pool<FloatLabel> floatLabels;
        readonly Pool<FloatLabel> warnings;
        readonly Pool<FloatLabel> locks;   // a rock the main base has not opened: a lock picture and the level (17 Nov)
        readonly List<Floater> floaters = new List<Floater>();
        Camera cam;

        public WorldOverlay(Canvas canvas, UiCatalog catalog)
        {
            this.canvas = canvas;
            this.catalog = catalog;
            layer = UiKit.Rect("WorldOverlay", canvas.transform);
            layer.Fill();
            layer.SetAsFirstSibling();
            counters = new Pool<Counter>(MakeCounter, c => c.rect.gameObject);
            bars = new Pool<Bar>(MakeBar, b => b.rect.gameObject);
            waves = new Pool<WaveRow>(MakeWaveRow, w => w.rect.gameObject);
            alarms = new Pool<Alarm>(MakeAlarm, a => a.rect.gameObject);
            floatLabels = new Pool<FloatLabel>(MakeFloatLabel, f => f.rect.gameObject);
            warnings = new Pool<FloatLabel>(MakeWarning, f => f.rect.gameObject);
            locks = new Pool<FloatLabel>(MakeLock, f => f.rect.gameObject);
        }

        Counter MakeCounter()
        {
            var back = UiKit.Image("counter", layer, new Color(UiLook.Ink.r, UiLook.Ink.g, UiLook.Ink.b, 0.92f));   // the card's ink and line (19 Nov)
            back.gameObject.AddComponent<Outline>().effectColor = UiLook.Line;
            var c = new Counter { rect = back.rectTransform, back = back };
            c.rect.Place(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0), Vector2.zero, new Vector2(58, 20));
            c.icon = UiKit.Image("icon", back.transform, Color.white);
            c.icon.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(3, 0), new Vector2(15, 15));
            c.text = UiLook.Label("n", back.transform, "", 14, UiKit.Text, TextAnchor.MiddleLeft);
            c.text.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(20, 0), new Vector2(38, 0));
            // The second hopper of a two input building, side by side.
            for (int i = 0; i < 2; i++)
            {
                c.icons2[i] = UiKit.Image("icon" + (i + 2), back.transform, Color.white);
                c.icons2[i].rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(61 + i * 58, 0), new Vector2(15, 15));
                c.texts2[i] = UiLook.Label("n" + (i + 2), back.transform, "", 14, UiKit.Text, TextAnchor.MiddleLeft);
                c.texts2[i].rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(78 + i * 58, 0), new Vector2(38, 0));
            }
            return c;
        }

        Bar MakeBar()
        {
            var back = UiKit.Image("health", layer, new Color(0, 0, 0, 0.8f));
            var b = new Bar { rect = back.rectTransform };
            b.rect.Place(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0), Vector2.zero, new Vector2(40, 6));
            b.fill = UiKit.Image("fill", back.transform, UiKit.Good);
            b.fill.rectTransform.Place(new Vector2(0, 0), new Vector2(0, 1), new Vector2(0, 0.5f), new Vector2(1, 0), new Vector2(38, -2));
            return b;
        }

        WaveRow MakeWaveRow()
        {
            var back = UiLook.Card("wave", layer, true);
            back.color = UiLook.WarnInk;
            back.raycastTarget = false;
            var w = new WaveRow { rect = back.rectTransform };
            w.rect.Place(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0), Vector2.zero, new Vector2(200, 46));
            w.title = UiLook.Label("title", back.transform, "Tonight", 12, UiKit.Flame, TextAnchor.UpperCenter, true);
            w.title.rectTransform.Place(new Vector2(0, 1), new Vector2(1, 1), new Vector2(0.5f, 1), new Vector2(0, -3), new Vector2(0, 14));
            for (int i = 0; i < w.icons.Length; i++)
            {
                UiKit.MakeWaveIcon(back.transform, out w.icons[i], out w.rings[i], out w.counts[i], out w.tags[i]);
            }
            return w;
        }

        // FTT-100: smaller, and half see-through (one group alpha for the disc and both texts) so the tower under it shows.
        const float AlarmAlpha = 0.5f;
        Alarm MakeAlarm()
        {
            var disc = UiKit.Image("alarm", layer, UiKit.Bad, UiKit.Circle);
            disc.gameObject.AddComponent<CanvasGroup>().alpha = AlarmAlpha;
            var a = new Alarm { rect = disc.rectTransform, disc = disc };
            a.rect.Place(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0), Vector2.zero, new Vector2(24, 24));
            UiKit.Label("mark", disc.transform, "!", 18, Color.white, TextAnchor.MiddleCenter, true).rectTransform.Fill();
            var t = UiKit.Label("empty", disc.transform, "EMPTY", 10, UiKit.Bad, TextAnchor.MiddleCenter, true);
            t.rectTransform.Place(new Vector2(0.5f, 0), new Vector2(0.5f, 0), new Vector2(0.5f, 1), new Vector2(0, -1), new Vector2(56, 12));
            return a;
        }

        FloatLabel MakeFloatLabel()
        {
            var back = UiKit.Image("float", layer, FloatBack);
            back.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(10, 26));
            var t = UiKit.Label("text", back.transform, "", 17, UiKit.Text, TextAnchor.MiddleCenter, true);
            t.rectTransform.Fill();
            return new FloatLabel { rect = back.rectTransform, text = t, back = back };
        }

        FloatLabel MakeLock()
        {
            var back = UiKit.Image("lock", layer, new Color(UiLook.Ink.r, UiLook.Ink.g, UiLook.Ink.b, 0.92f));
            back.gameObject.AddComponent<Outline>().effectColor = UiLook.Line;
            back.raycastTarget = false;
            back.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0), Vector2.zero, new Vector2(40, 22));
            var pic = UiKit.Image("pic", back.transform, Color.white);
            pic.raycastTarget = false;
            UiIcons.Apply(pic, UiIcons.Group.Controls, "lock", UiKit.Gold);
            pic.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(2, 0), new Vector2(18, 18));
            var t = UiLook.Label("level", back.transform, "", 13, UiKit.Gold, TextAnchor.MiddleLeft);
            t.raycastTarget = false;
            t.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(21, 0), new Vector2(-21, 0));
            return new FloatLabel { rect = back.rectTransform, text = t };
        }

        FloatLabel MakeWarning()
        {
            var back = UiKit.Image("warning", layer, new Color(UiLook.Ink.r, UiLook.Ink.g, UiLook.Ink.b, 0.94f));   // the card's ink (19 Nov)
            back.gameObject.AddComponent<Outline>().effectColor = new Color(1f, 0.78f, 0.2f, 0.7f);
            back.rectTransform.Place(Vector2.zero, Vector2.zero, new Vector2(0.5f, 0), Vector2.zero, new Vector2(300, 22));
            var mark = UiKit.Image("mark", back.transform, new Color(1f, 0.78f, 0.2f), UiKit.Circle);
            mark.rectTransform.Place(new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(0, 0.5f), new Vector2(4, 0), new Vector2(16, 16));
            UiKit.Label("!", mark.transform, "!", 13, Color.black, TextAnchor.MiddleCenter, true).rectTransform.Fill();
            var t = UiLook.Label("text", back.transform, "", 13, new Color(1f, 0.85f, 0.45f), TextAnchor.MiddleLeft);
            t.rectTransform.Place(new Vector2(0, 0), new Vector2(1, 1), new Vector2(0, 0.5f), new Vector2(24, 0), new Vector2(-28, 0));
            return new FloatLabel { rect = back.rectTransform, text = t };
        }

        // The gentle warning on a storehouse: an item a tower needs is going into the pile while
        // that tower stands empty. Returns the line, or null when all is well.
        string StoreWarning(UiBuilding store, UiState s)
        {
            foreach (var item in store.arriving)
                foreach (var t in s.buildings)
                {
                    if (t.wrecked || (!t.hasHopper && !t.showsAmmo) || (t.showsAmmo ? t.ammo.Count > 0 : t.hopper.count > 0)) continue;
                    var row = catalog.Row(t.kind);
                    if (row == null || !row.isTower || !t.accepts.Contains(item)) continue;
                    string tower = "the " + row.label.ToLower();
                    return catalog.ItemName(item) + " is going into the storehouse while " + tower + " is empty";
                }
            return null;
        }

        // A short text that rises and fades over the world, like "+10 wood".
        public void Float(string text, Vector2 simPos, Color color) => floaters.Add(new Floater { text = text, world = Ghost.Ground(simPos, 2.5f), color = color });

        // Is this ground spot (sim metres) seen by the player? Set by the bridge to the shared
        // test in World/Core, so a sign and the body under it never disagree. Null: all seen.
        // Enemy health bars belong to the world renderer in the game (one call for the whole crowd).
        // Only the UI test scene turns these on.
        public bool EnemyBars;
        // Screen pixels at the top that the strip and its lines cover; a sign whose spot lands there is
        // not drawn, it would only show through the strip's bands (12 Nov).
        public float TopCoverPx;

        // Where a world spot lands on the canvas. False when it is outside the camera picture: every sign goes through here.
        bool ToCanvas(Vector3 world, out Vector2 pos, float margin = 40f)
        {
            pos = default;
            var sp = cam.WorldToScreenPoint(world);
            if (sp.z <= 0f) return false;
            if (sp.x < -margin || sp.y < -margin || sp.x > Screen.width + margin || sp.y > Screen.height + margin) return false;
            float k = canvas.scaleFactor > 0 ? canvas.scaleFactor : 1f;
            // A sign grows up from its spot, about 22 high: keep its top clear of the strip.
            if (TopCoverPx > 0f && sp.y + 22f * k > Screen.height - TopCoverPx) return false;
            pos = new Vector2(sp.x / k, sp.y / k);
            return true;
        }

        // One hopper on a counter: its item's picture and "count/max", amber when two or fewer are left.
        void HopperCount(Image icon, Text text, UiHopper h)
        {
            UiIcons.Apply(icon, UiIcons.Group.Items, h.item, h.item != null ? catalog.ItemColor(h.item) : new Color(0.3f, 0.3f, 0.3f));
            text.text = h.count + "/" + h.max;
            text.color = h.count <= 2 ? new Color(1f, 0.75f, 0.3f) : UiKit.Text;
        }

        static void Dim(Image icon, Text text, bool lit)
        {
            float a = lit ? 1f : 0.35f;
            var ic = icon.color; ic.a = a; icon.color = ic;
            var tc = text.color; tc.a = a; text.color = tc;
            icon.rectTransform.localScale = lit ? new Vector3(1.35f, 1.35f, 1) : Vector3.one;
        }

        void AmmoBar(Vector2 at, int n, int max, Color col, float height = 6f)
        {
            var b = bars.Take();
            b.rect.anchoredPosition = at;
            b.rect.sizeDelta = new Vector2(44, height);
            float f = max > 0 ? Mathf.Clamp01(n / (float)max) : 0f;
            b.fill.rectTransform.sizeDelta = new Vector2(42 * f, -2);
            b.fill.color = col;
        }

        void HealthBar(Vector3 world, float hp, float maxHp, float width)
        {
            if (maxHp <= 0 || hp >= maxHp || bars.Used >= MaxHealthBars) return;
            if (!ToCanvas(world, out var p)) return;
            var b = bars.Take();
            b.rect.anchoredPosition = p;
            b.rect.sizeDelta = new Vector2(width, 6);
            float f = Mathf.Clamp01(hp / maxHp);
            b.fill.rectTransform.sizeDelta = new Vector2((width - 2) * f, -2);
            b.fill.color = f > 0.5f ? UiKit.Good : f > 0.25f ? new Color(1f, 0.8f, 0.2f) : UiKit.Bad;
        }

        // The rock the pointer is on (set by the world clicks each frame, 0 none): the only one whose lock shows.
        public int LockHover;

        public void Refresh(UiState s, Camera camera)
        {
            cam = camera;
            counters.Begin(); bars.Begin(); waves.Begin(); alarms.Begin(); floatLabels.Begin(); warnings.Begin(); locks.Begin();
            if (cam == null) { End(); return; }
            bool night = s.clock.phase == UiPhase.Night;
            FillBodies(s);
            foreach (var b in s.buildings) BuildingLabels(s, b, night);
            BeltRuinLabels(s);
            HealthBars(s);
            WaveTags(s);
            FloatingWords();
            LockedNodes(s);
            LockHover = 0;
            End();
        }

        // The small rubble sign over a ruin, a building's or a belt piece's: one block for both.
        void RuinSign(Vector2 at)
        {
            if (!ToCanvas(Ghost.Ground(at, 1.2f), out var rp)) return;
            var rc = counters.Take();
            rc.rect.anchoredPosition = rp;
            rc.rect.sizeDelta = new Vector2(58, 20);
            for (int k = 0; k < 2; k++) { rc.icons2[k].enabled = false; rc.texts2[k].enabled = false; }
            UiIcons.Apply(rc.icon, UiIcons.Group.Buildings, "ruin", new Color(0.45f, 0.42f, 0.4f));
            rc.text.text = "ruin";
            rc.text.color = UiKit.TextDim;
        }

        // A ruined belt piece (FTT-317): the same small rubble sign a building ruin has.
        void BeltRuinLabels(UiState s)
        {
            var gaps = new List<(int, float, float)>();
            foreach (var g in s.beltGaps) { var m = (g.from + g.to) / 2f; gaps.Add((g.id, m.x, m.y)); }
            foreach (var (_, x, y) in BeltRuinPlan.Labelled(gaps))
            {
                RuinSign(new Vector2(x, y));
            }
        }

        // What floats over one building: its health bar, then one of a ruin sign, a coming down tag, a stuck tag, the empty alarm, ammo bars or its hopper counter.
        void BuildingLabels(UiState s, UiBuilding b, bool night)
        {
            var row = catalog.Row(b.kind);
            float size = row != null ? row.size : PlacementTool.Tile;
            if (b.wrecked)
            {
                // A ruin: only a small rubble sign, no counter, no alarm, no health bar.
                RuinSign(b.pos);
                return;
            }
            var top = BuildingTop(b, row);
            HealthBar(Ghost.Ground(b.pos, BuildingHeight(row) + 0.2f), b.hp, b.maxHp, Mathf.Clamp(size * 16f, 30f, 60f));
            // Coming down (12 Nov: five Remove clicks on a junction because nothing said so): a tag over it
            // with how far along it is; its counters step aside.
            if (ComingDownTag(s, b.id, b.takeDownProgress, top)) return;
            if (row == null) return;
            // A router stuck with an item none of its exits takes (sim NoTaker, 14 Nov): a "Stuck" tag over it, like
            // EMPTY on a tower, with the item; the card says where its exits go.
            if (b.idle == "NoTaker")
            {
                if (ToCanvas(top, out var sp))
                {
                    var w = warnings.Take();
                    w.text.text = "Stuck" + (b.hasHopper && !string.IsNullOrEmpty(b.hopper.item) ? ": " + catalog.ItemName(b.hopper.item).ToLowerInvariant() : "");
                    w.rect.sizeDelta = new Vector2(w.text.preferredWidth + 34, 22);
                    w.rect.anchoredPosition = sp + new Vector2(0, 8);
                }
                return;
            }
            // FTT-483: a building with an amber or red lantern says why in plain words over it (LightWords.StoppedTag), above its counter.
            string stoppedWhy = LightWords.StoppedTag(b.light, b.lightReason, b.kind, row.isTower);
            if (stoppedWhy != null && ToCanvas(top, out var stopPos))
            {
                var sw = warnings.Take();
                sw.text.text = stoppedWhy;
                sw.rect.sizeDelta = new Vector2(sw.text.preferredWidth + 34, 22);
                sw.rect.anchoredPosition = stopPos + new Vector2(0, 30);
            }
            bool empty = b.showsAmmo ? b.ammo.Count == 0 : b.hasHopper && b.hopper.count <= 0;
            if (row.isTower && night && empty)
            {
                if (ToCanvas(top, out var ap))
                {
                    var a = alarms.Take();
                    float pulse = 1f + 0.18f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f));
                    a.rect.anchoredPosition = ap + new Vector2(0, 10);
                    a.rect.localScale = new Vector3(pulse, pulse, 1);
                }
                return;
            }
            if (b.showsAmmo)
            {
                // Two layers: the best ammo it holds on top, full width when that store is full, and
                // the next one as a thinner bar under it, each in its item's colour.
                if (!ToCanvas(top, out var ap2)) return;
                if (b.ammo.Count > 0) AmmoBar(ap2 + new Vector2(0, 12), b.ammo[0].shots, b.ammo[0].maxShots, catalog.ItemColor(b.ammo[0].item));
                if (b.ammo.Count > 1) AmmoBar(ap2 + new Vector2(0, 7), b.ammo[1].shots, b.ammo[1].maxShots, catalog.ItemColor(b.ammo[1].item), 4f);
                return;
            }
            if ((row.showsHopper && b.hasHopper) || row.showsPile)
            {
                if (!ToCanvas(top, out var cp)) return;
                CounterOver(s, b, row, cp);
            }
        }

        // The counter over a building: what that store itself holds (its one kind), else what its hoppers hold, the ammo fired last kept bright.
        // One home for what the signs over a building stand on: its drawn height (2 m when the catalog has no row), the point above it its
        // signs hang from, and the size of a store's counter at scale 1.
        static readonly Vector2 StoreSize = new Vector2(86f, 20f);
        static float BuildingHeight(BarRow row) => row != null ? row.height : 2f;
        static Vector3 BuildingTop(UiBuilding b, BarRow row) => Ghost.Ground(b.pos, BuildingHeight(row) + 0.4f);

        // Each building's upright line on the canvas this frame (foot to top), for the store counters to keep clear of.
        readonly List<(int id, float x, float foot, float top)> bodies = new List<(int, float, float, float)>();
        void FillBodies(UiState s)
        {
            bodies.Clear();
            foreach (var b in s.buildings)
            {
                if (b.wrecked) continue;
                var row = catalog.Row(b.kind);
                if (!ToCanvas(Ghost.Ground(b.pos, 0f), out var foot, 400f) || !ToCanvas(BuildingTop(b, row), out var top, 400f)) continue;
                bodies.Add((b.id, foot.x, foot.y, top.y));
            }
        }
        void CounterOver(UiState s, UiBuilding b, BarRow row, Vector2 cp)
        {
            var c = counters.Take();
            c.rect.anchoredPosition = cp + new Vector2(0, 8);
            int extra = row.showsPile ? 0 : Mathf.Min(2, b.moreHoppers.Count);
            c.icon.rectTransform.localScale = Vector3.one;
            for (int k = 0; k < 2; k++) c.icons2[k].rectTransform.localScale = Vector3.one;
            // A store's label is the big obvious one (his words, 26 Nov): its own "72 / 150" with its kind's icon, drawn 1.7 times the size.
            // FTT-455: a store's counter shrinks until it lies over no other building (MakerPlan.StoreLabelScale).
            float storeScale = row.showsPile ? MakerPlan.StoreLabelScale(b.id, cp.x, cp.y + 8f, StoreSize.x, StoreSize.y, bodies) : 1f;
            c.rect.sizeDelta = row.showsPile ? StoreSize : new Vector2(58 + extra * 58, 20);
            c.rect.localScale = row.showsPile ? new Vector3(storeScale, storeScale, 1f) : Vector3.one;
            c.text.rectTransform.sizeDelta = new Vector2(row.showsPile ? 64 : 38, 0);
            for (int k = 0; k < 2; k++)
            {
                bool on = k < extra;
                c.icons2[k].enabled = on; c.texts2[k].enabled = on;
                if (on) HopperCount(c.icons2[k], c.texts2[k], b.moreHoppers[k]);
            }
            if (row.showsPile && b.arriving.Count > 0)
            {
                var line = StoreWarning(b, s);
                if (line != null)
                {
                    var w = warnings.Take();
                    w.text.text = line;
                    w.rect.sizeDelta = new Vector2(w.text.preferredWidth + 34, 22);
                    w.rect.anchoredPosition = cp + new Vector2(0, 8 + 20 * storeScale + 8);   // above the store label
                }
            }
            if (row.showsPile)
            {
                var own = MakerPlan.StoreCounter(b.hopper.item, b.hopper.count, b.hopper.max);
                if (own.itemIcon) UiIcons.Apply(c.icon, UiIcons.Group.Items, b.hopper.item, catalog.ItemColor(b.hopper.item));   // the kind it holds
                else UiIcons.Apply(c.icon, UiIcons.Group.Buildings, b.kind, UiKit.Gold);   // empty: the store's own picture
                c.text.text = own.text;
                c.text.color = UiKit.Text;
            }
            else HopperCount(c.icon, c.text, b.hopper);
            // The ammo the tower fired last is bright; the others step back.
            if (!row.showsPile && extra > 0 && b.lastAmmo != null)
            {
                Dim(c.icon, c.text, b.hopper.item == b.lastAmmo);
                for (int k = 0; k < extra; k++) Dim(c.icons2[k], c.texts2[k], b.moreHoppers[k].item == b.lastAmmo);
            }
        }

        // A health bar over every hurt wall, trap row, unit and enemy, and over the base's flame.
        void HealthBars(UiState s)
        {
            foreach (var w in s.walls) HealthBar(Ghost.Ground((w.from + w.to) / 2f, 1.8f), w.hp, w.maxHp, 36f);
            // A trap row's uses left as its health (18 Nov evening, Yassine: a trap that runs out needs a bar he can see): hidden full.
            foreach (var t in s.traps) HealthBar(Ghost.Ground((t.from + t.to) / 2f, 0.9f), t.charges, t.maxCharges, 36f);
            for (int i = 0; i < s.unitCount; i++) HealthBar(Ghost.Ground(s.units[i].pos, 2.1f), s.units[i].hp, s.units[i].maxHp, 26f);
            if (EnemyBars) for (int i = 0; i < s.enemyCount; i++) HealthBar(Ghost.Ground(s.enemies[i].pos, 2.1f), s.enemies[i].hp, s.enemies[i].maxHp, 26f);
            // Above the flame, which grows about a metre a level (4.5 m tall at level 5).
            HealthBar(Ghost.Ground(s.hearthfire.pos, Mathf.Max(3.4f, s.hearthfire.level + 0.5f)), s.hearthfire.hp, s.hearthfire.maxHp, 70f);
        }

        // At dusk, tonight's wave over each outpost that sees a rift: the boss first, then the rest in the game's order.
        void WaveTags(UiState s)
        {
            // Tonight's wave over each outpost that sees a rift, during dusk.
            if (s.clock.phase == UiPhase.Dusk)
                foreach (var o in s.outposts)
                    foreach (var r in s.rifts)
                    {
                        bool endless = s.endlessPerMinute > 0;
                        if (!r.open || !r.visible || (r.nextWave.Count == 0 && !endless)) continue;
                        if ((r.pos - o.pos).magnitude > o.radius) continue;
                        if (!ToCanvas(Ghost.Ground(o.pos, 3.5f), out var wp, 120f)) continue;
                        var row = waves.Take();
                        row.rect.anchoredPosition = wp;
                        row.title.text = endless ? "Endless: about " + Mathf.RoundToInt(s.endlessPerMinute) + " a minute" : "Tonight";
                        if (endless)
                        {
                            for (int i = 0; i < row.icons.Length; i++) { row.icons[i].enabled = false; row.counts[i].enabled = false; row.rings[i].enabled = false; row.tags[i].enabled = false; }
                            row.rect.sizeDelta = new Vector2(200, 22);
                            continue;
                        }
                        // The boss first, then the rest in the sim's order.
                        ordered.Clear();
                        foreach (var e in r.nextWave) if (catalog.IsBoss(e.enemyKind)) ordered.Add(e);
                        foreach (var e in r.nextWave) if (!catalog.IsBoss(e.enemyKind)) ordered.Add(e);
                        int n = Mathf.Min(row.icons.Length, ordered.Count);
                        bool anyBoss = n > 0 && catalog.IsBoss(ordered[0].enemyKind);
                        float x = 8f;
                        for (int i = 0; i < row.icons.Length; i++)
                        {
                            bool on = i < n;
                            row.icons[i].enabled = on; row.counts[i].enabled = on;
                            if (!on) { row.rings[i].enabled = false; row.tags[i].enabled = false; continue; }
                            var e = ordered[i];
                            x += UiKit.WaveIcon(row.icons[i], row.rings[i], row.counts[i], row.tags[i], catalog.EnemyColor(e.enemyKind), e.count, catalog.IsBoss(e.enemyKind), x, 5f, e.enemyKind);
                        }
                        row.rect.sizeDelta = new Vector2(x, anyBoss ? 66 : 46);
                    }
        }

        // The words that float up from a spot and fade (a refund, a refusal): two seconds each.
        void FloatingWords()
        {
            for (int i = floaters.Count - 1; i >= 0; i--)
            {
                var f = floaters[i];
                f.age += Time.unscaledDeltaTime;
                if (f.age > 2f) { floaters.RemoveAt(i); continue; }
                if (!ToCanvas(f.world + Vector3.up * f.age * 1.2f, out var fp)) continue;
                var l = floatLabels.Take();
                l.rect.anchoredPosition = fp;
                l.text.text = f.text;
                l.rect.sizeDelta = new Vector2(l.text.preferredWidth + 16f, 26f);
                var col = f.color; col.a = Mathf.Clamp01(2f - f.age);
                l.text.color = col;
                var shade = FloatBack; shade.a *= col.a;
                l.back.color = shade;
            }
        }

        // A rock whose ore the core has not opened yet: "Core level 3" over it (11 Nov, sim locked_<level>).
        void LockedNodes(UiState s)
        {
            // A guided game shows them only on a step about the core (12 Nov: "Core level 2" signs everywhere).
            if (TopStrip.GuidedGame(s) && !s.tutorial.allow.Contains("core:grow")) return;
            foreach (var n in s.nodes)
            {
                if (n.openLevel <= s.hearthfire.level || n.remaining <= 0) continue;
                if (n.id != LockHover) continue;   // 25 Nov (cosmetic-world, his words: "a lock and 3 all the time, it should be on hover"): only over the rock the pointer is on
                if (!ToCanvas(Ghost.Ground(n.pos, 1.5f), out var p)) continue;
                // A lock picture and the level, not words (17 Nov, a dozen "Hearthfire level 2" signs on one screen); the words
                // are in the pointer's line over the rock.
                var w = locks.Take();
                w.text.text = ReasonWords.NodeLock(n.openLevel);
                w.rect.sizeDelta = new Vector2(21f + w.text.preferredWidth + 8f, 22f);
                w.rect.anchoredPosition = p;
            }
        }

        // The "Coming down 40%" tag over a thing on its way out. True when it drew one.
        bool ComingDownTag(UiState s, int id, float progress, Vector3 over)
        {
            float p = progress;
            bool down = p > 0f;
            foreach (var site in s.sites) if (site.id == id && site.down) { down = true; p = Mathf.Max(p, site.progress); }
            if (!down || !ToCanvas(over, out var at)) return down;
            var w = warnings.Take();
            w.text.text = ReasonWords.ComingDown(p);
            w.rect.sizeDelta = new Vector2(w.text.preferredWidth + 34, 22);
            w.rect.anchoredPosition = at + new Vector2(0, 8);
            return true;
        }

        void HideAllUnder(Rect r) { counters.HideUnder(r); bars.HideUnder(r); waves.HideUnder(r); alarms.HideUnder(r); floatLabels.HideUnder(r); warnings.HideUnder(r); locks.HideUnder(r); }

        // Shots: how many tags of this frame overlap r while still showing (0 once HideUnder did its job).
        public int ShownUnder(Rect r) => counters.CountUnder(r) + bars.CountUnder(r) + waves.CountUnder(r) + alarms.CountUnder(r) + floatLabels.CountUnder(r) + warnings.CountUnder(r) + locks.CountUnder(r);

        // Shots: the words of every "Stuck" tag showing now.
        public List<string> StuckTags()
        {
            var into = new List<string>();
            warnings.Each(w => { if (w.text.gameObject.activeInHierarchy && w.text.text.StartsWith("Stuck")) into.Add(w.text.text); });
            return into;
        }

        void End()
        {
            if (MessageBox is Rect m) HideAllUnder(m);
            if (BannerBox is Rect bb) HideAllUnder(bb);
            counters.End(); bars.End(); waves.End(); alarms.End(); floatLabels.End(); warnings.End(); locks.End();
        }
    }
}
