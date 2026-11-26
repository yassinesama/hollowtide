using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace Hollowtide.UI
{
    // The minimap, bottom right: the whole map drawn from the state into one small texture, about
    // ten times a second (never one object per dot). Ground green, water blue (pale when frozen),
    // rock dark grey, the fog black; the Hearthfire a flame dot, buildings small squares in their
    // bar colour (towers a little bigger), belts thin lines, the hero a white dot, units smaller
    // white dots, seen enemies red, rifts purple, outposts a ring, and the camera's view a white
    // frame. A tap moves the camera there; a tap on the hero dot re-locks it on him.
    public class Minimap
    {
        const int Px = 160;                 // texture side in pixels
        const float Every = 0.1f;           // seconds between redraws

        readonly UiCatalog catalog;
        readonly RectTransform root;
        readonly RawImage image;
        readonly Texture2D tex;
        readonly Color32[] px = new Color32[Px * Px];
        Color32[] baseLayer;                // terrain under the fog, cached per terrain version
        int baseVersion = -1;
        float last = -1f;
        UiState state;
        Camera cam;
        public System.Action<Vector2> OnGo;
        public System.Action OnFindHero;
        // The alerts on now (set by the chips each frame): flyers coming (bats, kites) get their own ring where they are (19 Nov).
        public System.Collections.Generic.List<(string kind, Vector2 at)> Marks;
        public System.Func<Ray, Vector2?> PickGround;   // the world's ground pick, plateaus and ramps; unset: the flat plane

        static readonly Color32 Ground = new Color32(86, 140, 62, 255), Water = new Color32(46, 92, 170, 255), Ice = new Color32(170, 205, 235, 255),
            Rock = new Color32(70, 68, 66, 255), Dark = new Color32(8, 8, 10, 255), BeltC = new Color32(60, 45, 35, 255),
            Hero = new Color32(255, 255, 255, 255), Units = new Color32(90, 200, 255, 255), Enemy = new Color32(230, 40, 40, 255), RiftC = new Color32(160, 70, 200, 255),
            Fire = new Color32(255, 150, 40, 255), Frame = new Color32(255, 255, 255, 255), Outpost = new Color32(230, 200, 120, 255),
            Wake = new Color32(255, 170, 60, 255), Dry = new Color32(255, 60, 40, 255),
            Forest = new Color32(30, 80, 35, 255), Plateau = new Color32(196, 172, 118, 255), Ramp = new Color32(232, 220, 180, 255);

        public RectTransform Root => root;

        public Minimap(Transform parent, UiCatalog catalog, float size, Vector2 offsetFromBottomRight)
        {
            this.catalog = catalog;
            var frame = UiKit.Framed("Minimap", parent, UiKit.Panel);
            frame.raycastTarget = true;
            root = frame.rectTransform.Place(new Vector2(1, 0), new Vector2(1, 0), new Vector2(1, 0), offsetFromBottomRight, new Vector2(size, size));
            tex = new Texture2D(Px, Px, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
            var go = UiKit.Rect("map", frame.transform).Fill(3f).gameObject;
            image = go.AddComponent<RawImage>();
            image.texture = tex;
            image.raycastTarget = true;
            var trig = go.AddComponent<EventTrigger>();
            var e = new EventTrigger.Entry { eventID = EventTriggerType.PointerClick };
            e.callback.AddListener(d => Clicked((PointerEventData)d));
            trig.triggers.Add(e);
        }

        public void Place(Vector2 offsetFromBottomRight, float size)
        {
            root.anchoredPosition = offsetFromBottomRight;
            root.sizeDelta = new Vector2(size, size);
        }

        Rect Bounds => state != null && state.map.bounds.width > 0 ? state.map.bounds : new Rect(-60, -60, 120, 120);

        Vector2 ToSim(Vector2 uv) { var b = Bounds; return new Vector2(b.xMin + uv.x * b.width, b.yMin + uv.y * b.height); }

        bool ToPx(Vector2 sim, out int x, out int y)
        {
            var b = Bounds;
            x = Mathf.FloorToInt((sim.x - b.xMin) / b.width * Px);
            y = Mathf.FloorToInt((sim.y - b.yMin) / b.height * Px);
            return x >= 0 && y >= 0 && x < Px && y < Px;
        }

        void Clicked(PointerEventData d)
        {
            if (state == null) return;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(image.rectTransform, d.position, d.pressEventCamera, out var local);
            var r = image.rectTransform.rect;
            var uv = new Vector2((local.x - r.xMin) / r.width, (local.y - r.yMin) / r.height);
            var sim = ToSim(uv);
            // A tap on an alert's ring jumps there (10 Nov).
            float ring = Bounds.width / Px * 8f;
            foreach (var p in state.attackPings) if (p.age < AlertPlan.AttackSeconds && (sim - p.pos).magnitude < ring) { OnGo?.Invoke(p.pos); return; }
            foreach (var p in state.spottedPings) if (p.age < AlertPlan.SpottedSeconds && (sim - p.pos).magnitude < ring) { OnGo?.Invoke(p.pos); return; }
            if (Marks != null) foreach (var m in Marks) if (m.kind == AlertPlan.AirAlert && (sim - m.at).magnitude < ring) { OnGo?.Invoke(m.at); return; }
            // A tap close to the hero dot re-locks the camera on him.
            float near = Bounds.width / Px * 5f;
            if (!state.hero.dead && (sim - state.hero.pos).magnitude < near) { OnFindHero?.Invoke(); return; }
            OnGo?.Invoke(sim);
        }

        // The fog cell under a spot, -1 off the grid. The minimap reads the same grid the world does.
        int Cell(Vector2 sim)
        {
            var m = state.map;
            if (m.width <= 0 || m.cellSize <= 0) return -1;
            var b = m.bounds;
            int cx = Mathf.FloorToInt((sim.x - b.xMin) / m.cellSize), cy = Mathf.FloorToInt((sim.y - b.yMin) / m.cellSize);
            if (cx < 0 || cy < 0 || cx >= m.width || cy >= m.height) return -1;
            return cy * m.width + cx;
        }

        // Is this spot seen? Fog bytes from the map grid; no grid means everything is seen.
        bool Seen(Vector2 sim) => state.map.fog == null || MapFog.Shade(state.map.fog, state.map.explored, Cell(sim)) == MapFog.Clear;

        // Seen at least once (in sight now counts). Without the game's memory, only in sight counts.
        bool Ever(Vector2 sim) => state.map.fog == null || MapFog.Shade(state.map.fog, state.map.explored, Cell(sim)) != MapFog.Dark;

        static readonly Color32 GapRed = new Color32(255, 30, 20, 255);
        static Color32 Dim(Color32 c) => new Color32((byte)(c.r * 0.4f), (byte)(c.g * 0.4f), (byte)(c.b * 0.45f), 255);

        void BuildBase()
        {
            var m = state.map;
            baseLayer ??= new Color32[Px * Px];
            for (int y = 0; y < Px; y++)
                for (int x = 0; x < Px; x++)
                {
                    var c = Ground;
                    if (m.terrain != null && m.width > 0)
                    {
                        var sim = ToSim(new Vector2((x + 0.5f) / Px, (y + 0.5f) / Px));
                        int cx = Mathf.FloorToInt((sim.x - m.bounds.xMin) / m.cellSize), cy = Mathf.FloorToInt((sim.y - m.bounds.yMin) / m.cellSize);
                        if (cx >= 0 && cy >= 0 && cx < m.width && cy < m.height)
                        {
                            byte t = m.terrain[cy * m.width + cx];
                            c = t == 1 ? Water : t == 2 ? Ice : t == 3 ? Rock : t == 4 ? Forest : t == 5 ? Plateau : t == 6 ? Ramp : Ground;
                        }
                    }
                    baseLayer[y * Px + x] = c;
                }
            baseVersion = m.terrainVersion;
        }

        // A dot is round once it is wider than 3 pixels; a square keeps its corners.
        void Dot(Vector2 sim, int r, Color32 c) => Fill(sim, r, c, r > 1);
        void Square(Vector2 sim, int r, Color32 c) => Fill(sim, r, c, false);

        void Fill(Vector2 sim, int r, Color32 c, bool round)
        {
            if (!ToPx(sim, out int x, out int y)) return;
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                {
                    int px2 = x + dx, py2 = y + dy;
                    if (px2 < 0 || py2 < 0 || px2 >= Px || py2 >= Px) continue;
                    if (round && dx * dx + dy * dy > r * r + 1) continue;
                    px[py2 * Px + px2] = c;
                }
        }

        // A square outline r pixels out from the middle.
        void SquareRing(Vector2 sim, int r, Color32 c)
        {
            if (!ToPx(sim, out int x, out int y)) return;
            for (int i = -r; i <= r; i++)
            {
                Put(x + i, y - r, c); Put(x + i, y + r, c);
                Put(x - r, y + i, c); Put(x + r, y + i, c);
            }
        }

        void Put(int x, int y, Color32 c) { if (x >= 0 && y >= 0 && x < Px && y < Px) px[y * Px + x] = c; }

        void Line(Vector2 a, Vector2 b, Color32 c)
        {
            var b0 = Bounds;
            float step = b0.width / Px * 0.7f;
            float len = (b - a).magnitude;
            int n = Mathf.Max(1, Mathf.CeilToInt(len / step));
            for (int i = 0; i <= n; i++)
                if (ToPx(Vector2.Lerp(a, b, i / (float)n), out int x, out int y)) px[y * Px + x] = c;
        }

        void Ring(Vector2 sim, float metres, Color32 c)
        {
            int n = 48;
            for (int i = 0; i < n; i++)
            {
                float a = i * Mathf.PI * 2f / n;
                if (ToPx(sim + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * metres, out int x, out int y)) px[y * Px + x] = c;
            }
        }

        // The camera's footprint on the ground: the four screen corners cast down.
        void CameraFrame()
        {
            if (cam == null) return;
            var plane = new Plane(Vector3.up, Vector3.zero);
            var corners = new Vector2[4];
            var screen = new[] { new Vector2(0, 0), new Vector2(Screen.width, 0), new Vector2(Screen.width, Screen.height), new Vector2(0, Screen.height) };
            for (int i = 0; i < 4; i++)
            {
                var ray = cam.ScreenPointToRay(screen[i]);
                var onGround = PickGround?.Invoke(ray);   // high ground too (11 Nov)
                if (onGround != null) { corners[i] = onGround.Value; continue; }
                if (!plane.Raycast(ray, out float d)) d = cam.farClipPlane;
                var p = ray.GetPoint(Mathf.Min(d, cam.farClipPlane));
                corners[i] = new Vector2(p.x, p.z);
            }
            for (int i = 0; i < 4; i++) Line(corners[i], corners[(i + 1) % 4], Frame);
        }

        public void Refresh(UiState s, Camera camera, System.Func<Vector2, bool> isSeen)
        {
            state = s; cam = camera;
            if (Time.unscaledTime - last < Every) return;
            last = Time.unscaledTime;
            if (baseLayer == null || baseVersion != s.map.terrainVersion) BuildBase();

            // Ground and the fog.
            for (int y = 0; y < Px; y++)
                for (int x = 0; x < Px; x++)
                {
                    int i = y * Px + x;
                    var sim = ToSim(new Vector2((x + 0.5f) / Px, (y + 0.5f) / Px));
                    px[i] = Seen(sim) ? baseLayer[i] : Ever(sim) ? Dim(baseLayer[i]) : Dark;
                }

            float beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 5f);   // the pulse of a waking rift and a dry tower
            // Things that stand still show wherever the map was seen once; nothing in never seen ground.
            foreach (var b in s.belts) if (Ever((b.from + b.to) / 2f)) Line(b.from, b.to, BeltC);
            foreach (var w in s.walls) if (Ever((w.from + w.to) / 2f)) Line(w.from, w.to, new Color32(150, 120, 80, 255));
            foreach (var o in s.outposts) Ring(o.pos, o.radius, Outpost);
            foreach (var b in s.buildings)
            {
                if (!Ever(b.pos)) continue;
                var row = catalog.Row(b.kind);
                Color32 c = row != null ? (Color32)row.icon : new Color32(150, 150, 150, 255);
                if (b.wrecked) c = new Color32(90, 85, 80, 255);
                Square(b.pos, row != null && row.isTower ? 2 : 1, c);
                // A dry tower (nothing to fire) blinks a red frame (10 Nov).
                if (b.dry && !b.wrecked && beat > 0.35f) SquareRing(b.pos, 4, Dry);
            }
            // A woken rift bright, a sleeping one dim (18 Nov).
            foreach (var r in s.rifts) if (Ever(r.pos)) Dot(r.pos, 3, r.open ? RiftC : new Color32(80, 40, 100, 200));
            // A rift sending for the first time tonight pulses through the day before (17 Nov), seen or not.
            foreach (var r in s.rifts) if (r.open && HollowtideUI.RiftIsNew(s, r)) Ring(r.pos, Bounds.width / Px * (4f + 4f * beat), new Color(1f, 0.8f, 0.3f));
            // The rift that wakes tonight pulses from dusk to dawn, seen or not (10 Nov).
            if (s.clock.phase != UiPhase.Day)
                foreach (var id in s.wakingRifts)
                {
                    var r = s.rifts.Find(x => x.id == id);
                    if (r == null) continue;
                    float px1 = Bounds.width / Px;
                    Ring(r.pos, px1 * (5f + 4f * beat), Wake);
                    Ring(r.pos, px1 * (5.5f + 4f * beat), Wake);
                }
            Dot(s.hearthfire.pos, 3, Fire);
            // 26 Nov (FTT-292): each hole in a wall line a pulsing red dot, seen or not (a hole is a thing to fix, not to scout).
            foreach (var gap in s.wallGaps) Dot(gap, 2 + (Mathf.Sin(Time.unscaledTime * 6f) > 0f ? 1 : 0), GapRed);
            for (int i = 0; i < s.unitCount; i++) Dot(s.units[i].pos, 1, Units);   // your units, easy to find (9 Nov)
            for (int i = 0; i < s.enemyCount; i++)
            {
                var p = s.enemies[i].pos;
                if (isSeen != null ? isSeen(p) : Seen(p)) Dot(p, 1, Enemy);
            }
            // The last few of a night (5 or fewer, 16 Nov): each one pulses bright, seen or not, so a stuck or hidden one is easy to spot.
            if (s.clock.phase == UiPhase.Night && NightLeftPlan.Few(NightLeftPlan.Left(s.nightEnemiesLeft, s.enemyCount)))
            {
                float px2 = Bounds.width / Px;
                for (int i = 0; i < s.enemyCount; i++) { Dot(s.enemies[i].pos, 2, Enemy); Ring(s.enemies[i].pos, px2 * (4f + 3f * beat), Enemy); }
            }
            if (!s.hero.dead) Dot(s.hero.pos, 2, Hero);
            // Alerts: a red ring growing at what is under attack, an amber one where enemies came in sight.
            float onePx = Bounds.width / Px;
            foreach (var p in s.spottedPings) if (p.age < AlertPlan.SpottedSeconds) { Ring(p.pos, onePx * AlertPlan.RingPixels(p.age), Wake); Dot(p.pos, 1, Wake); }
            foreach (var p in s.attackPings)
                if (p.age < AlertPlan.AttackSeconds)
                {
                    float r = AlertPlan.RingPixels(p.age);
                    Ring(p.pos, onePx * r, Enemy); Ring(p.pos, onePx * (r + 0.6f), Enemy);
                    Dot(p.pos, 1, Enemy);
                }
            // Flyers coming: an amber double ring where the game places them, growing again and again while the alert is on.
            if (Marks != null)
                foreach (var m in Marks)
                    if (m.kind == AlertPlan.AirAlert)
                    {
                        float r = AlertPlan.RingPixels(Time.unscaledTime);
                        Ring(m.at, onePx * r, Wake); Ring(m.at, onePx * (r + 0.6f), Wake);
                        Dot(m.at, 2, Wake);
                    }
            CameraFrame();

            tex.SetPixels32(px);
            tex.Apply(false);
        }
    }
}
