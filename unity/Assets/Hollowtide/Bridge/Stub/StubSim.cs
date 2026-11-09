using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;
using Hollowtide.UI;

namespace Hollowtide.Bridge.Stub
{
    // A stand in for the real sim, so the screen can be built before shift-sim's API lands. It loads
    // the real map and the real content names, then plays a scripted run: a wood belt through a
    // fletcher into an arrow tower, an iron belt through a forge into a storehouse, four towers round
    // the Hearthfire, runners and husks walking in straight lines from the rifts at night, the hero
    // carrying stacks between the storehouse and a tower, fog lifting around the hero.
    // None of this is gameplay: it is thrown away the day the real sim is wired.
    public sealed class StubSim : ISimSource
    {
        const float Dt = 0.05f, DaySeconds = 40, DuskSeconds = 10, NightSeconds = 40;
        const float BeltSpeed = 2f, Spacing = 0.6f;

        readonly List<string> items = new List<string>(), buildings = new List<string>(),
            enemies = new List<string>(), units = new List<string>(),
            projectiles = new List<string> { "arrow", "ironArrow", "fireArrow", "flame", "frost", "arc", "holyPulse", "rock", "firePot", "icePot" };
        public IReadOnlyList<string> ItemNames => items;
        public IReadOnlyList<string> BuildingNames => buildings;
        public IReadOnlyList<string> EnemyNames => enemies;
        public IReadOnlyList<string> UnitNames => units;
        public IReadOnlyList<string> ProjectileNames => projectiles;
        public IReadOnlyList<string> WallNames { get; } = new List<string> { "palisade", "stone", "gate" };
        public string EventName(int type) => type switch { 1 => "BuildingPlaced", 3 => "ShotFired", 4 => "Hit", 5 => "Died", 6 => "ItemArrived", 101 => "PhaseChanged", _ => "Event" + type };
        public MapView Map { get; } = new MapView();

        Caps caps;
        Random rng;
        int tick, day = 1, nextId = 1;
        byte phase;
        float phaseLeft = DaySeconds;

        class Lane
        {
            public List<(float x, float y)> Pts = new List<(float, float)>();
            public float[] Cum;
            public float Length;
            public float RefinerAt;       // distance where the item changes kind
            public int InKind, OutKind;
            public int EndBuilding;       // index in builds
            public List<(int kind, float s)> Items = new List<(int, float)>();
        }

        class Build { public int Id, Kind, Hopper, HopperMax, Rot; public float X, Y, Progress, Shot; public bool Tower; }
        readonly List<Lane> lanes = new List<Lane>();
        readonly List<Build> builds = new List<Build>();
        float spawnT, heroT;
        int storeIndex = -1;

        // Enemies by slot
        bool[] alive; int[] gen, ekind; float[] ex, ey, efacing, ehp, emax; byte[] estate;
        int high;
        // Projectiles
        readonly List<(float x, float y, float dx, float dy, int target, int kind, float left)> shots = new List<(float, float, float, float, int, int, float)>();

        float heroX, heroY, heroFacing;
        int heroStack, heroItem;
        (float x, float y)[] heroStops;
        int heroStop;
        float heroWait;

        int fogW, fogH; float fogCell = 4f, fogOX, fogOY; byte[] fog; int fogVersion = 1;
        int buildingVersion = 1, beltVersion = 1;
        readonly int[] pile = new int[64];

        public void Create(IReadOnlyDictionary<string, string> content, string map, ulong seed, Caps caps)
        {
            this.caps = caps;
            rng = new Random((int)seed);
            foreach (var (file, list) in new[] { ("items", items), ("buildings", buildings), ("enemies", enemies), ("units", units) })
                if (content.TryGetValue(file, out var text))
                    foreach (var p in JObject.Parse(text).Properties()) list.Add(p.Name);
            if (!content.TryGetValue(map, out var mapText)) throw new Exception("map not found in content: " + map);
            ReadMap(JObject.Parse(mapText));

            alive = new bool[caps.Enemies]; gen = new int[caps.Enemies]; ekind = new int[caps.Enemies];
            ex = new float[caps.Enemies]; ey = new float[caps.Enemies]; efacing = new float[caps.Enemies];
            ehp = new float[caps.Enemies]; emax = new float[caps.Enemies]; estate = new byte[caps.Enemies];

            fogW = (int)Math.Ceiling(Map.Width / fogCell); fogH = (int)Math.Ceiling(Map.Height / fogCell);
            fogOX = -Map.Width / 2; fogOY = -Map.Height / 2;
            fog = new byte[fogW * fogH];
            Reveal(0, 0, 22);

            ScriptFactory();
        }

        void ReadMap(JObject m)
        {
            Map.Name = (string)m["name"];
            Map.Width = (float)m["width"]; Map.Height = (float)m["height"];
            foreach (var n in m["nodes"])
                Map.Nodes.Add(new NodeView { Id = (string)n["id"], Kind = (string)n["kind"], X = (float)n["pos"][0], Y = (float)n["pos"][1],
                    Radius = (float)n["radius"], Amount = (int)n["amount"], Purity = n["purity"] != null ? (float)n["purity"] : 1f });
            foreach (var w in m["water"])
            {
                var wv = new WaterView { Id = (string)w["id"], Freezes = w["freezes"] != null && (bool)w["freezes"] };
                foreach (var p in w["polygon"]) wv.Polygon.Add(((float)p[0], (float)p[1]));
                Map.Water.Add(wv);
            }
            if (m["startPile"] is JObject sp)
                foreach (var p in sp.Properties()) { int i = items.IndexOf(p.Name); if (i >= 0 && i < pile.Length) pile[i] = (int)p.Value; }
            foreach (var r in m["rifts"]) Map.Rifts.Add(((string)r["id"], (float)r["pos"][0], (float)r["pos"][1]));
            if (m["ruins"] != null) foreach (var r in m["ruins"]) Map.Ruins.Add(((string)r["id"], (float)r["pos"][0], (float)r["pos"][1]));
        }

        NodeView Nearest(string kind)
        {
            NodeView best = null;
            foreach (var n in Map.Nodes)
                if (n.Kind == kind && (best == null || n.X * n.X + n.Y * n.Y < best.X * best.X + best.Y * best.Y)) best = n;
            return best;
        }

        int AddBuilding(string kind, float x, float y, bool tower = false, int rot = 0)
        {
            builds.Add(new Build { Id = nextId++, Kind = buildings.IndexOf(kind), X = x, Y = y, Tower = tower, HopperMax = tower ? 10 : 0, Rot = rot });
            return builds.Count - 1;
        }

        // Axis aligned lane: from a to the corner (a.x, b.y) to b.
        Lane AddLane(float ax, float ay, float bx, float by, int inKind, int outKind, int end)
        {
            var l = new Lane { InKind = inKind, OutKind = outKind, EndBuilding = end };
            l.Pts.Add((ax, ay));
            if (ax != bx && ay != by) l.Pts.Add((ax, by));
            l.Pts.Add((bx, by));
            l.Cum = new float[l.Pts.Count];
            for (int i = 1; i < l.Pts.Count; i++)
                l.Cum[i] = l.Cum[i - 1] + Math.Abs(l.Pts[i].x - l.Pts[i - 1].x) + Math.Abs(l.Pts[i].y - l.Pts[i - 1].y);
            l.Length = l.Cum[l.Pts.Count - 1];
            l.RefinerAt = l.Cum[1] * 0.5f;
            lanes.Add(l);
            return l;
        }

        void ScriptFactory()
        {
            AddBuilding("hearthfire", 0, 0);
            var t1 = AddBuilding("arrow_tower", 12, 10, true);
            AddBuilding("arrow_tower", -12, 10, true);
            AddBuilding("arrow_tower", 12, -10, true);
            AddBuilding("arrow_tower", -12, -10, true);
            storeIndex = AddBuilding("storehouse", 6, -14);

            var woods = Nearest("woods");
            var iron = Nearest("iron");
            int wood = items.IndexOf("wood"), arrow = items.IndexOf("arrow"), ore = items.IndexOf("iron_ore"), bar = items.IndexOf("iron");
            if (woods != null)
            {
                AddBuilding("lumber_camp", woods.X, woods.Y);
                var l = AddLane(woods.X, woods.Y - 1.5f, 12, 10 - 1.5f, wood, arrow, t1);
                var (fx, fy) = PointAt(l, l.RefinerAt);
                AddBuilding("fletcher", fx, fy);
            }
            if (iron != null)
            {
                AddBuilding("mine", iron.X, iron.Y);
                var l = AddLane(iron.X, iron.Y + 1.5f, 6, -14 + 2f, ore, bar, storeIndex);
                var (fx, fy) = PointAt(l, l.RefinerAt);
                AddBuilding("forge", fx, fy);
            }
            heroX = 2; heroY = -4;
            heroStops = new[] { (3f, -12f), (10f, 7f) };
            heroItem = arrow;
        }

        (float x, float y) PointAt(Lane l, float s)
        {
            for (int i = 1; i < l.Pts.Count; i++)
                if (s <= l.Cum[i] || i == l.Pts.Count - 1)
                {
                    float seg = l.Cum[i] - l.Cum[i - 1];
                    float k = seg > 0 ? (s - l.Cum[i - 1]) / seg : 0;
                    return (l.Pts[i - 1].x + (l.Pts[i].x - l.Pts[i - 1].x) * k, l.Pts[i - 1].y + (l.Pts[i].y - l.Pts[i - 1].y) * k);
                }
            return l.Pts[0];
        }

        (float x, float y) DirAt(Lane l, float s)
        {
            for (int i = 1; i < l.Pts.Count; i++)
                if (s <= l.Cum[i] || i == l.Pts.Count - 1)
                {
                    float dx = l.Pts[i].x - l.Pts[i - 1].x, dy = l.Pts[i].y - l.Pts[i - 1].y;
                    float len = (float)Math.Sqrt(dx * dx + dy * dy);
                    return len > 0 ? (dx / len, dy / len) : (1, 0);
                }
            return (1, 0);
        }

        // The stub takes the UI's placement commands so the UI can be tried against something that
        // moves: no costs, no overlap rules, just enough to see the thing appear.
        public bool Check(object command, out string reason) { reason = "unchecked"; return true; }

        public bool Apply(object command, out string reason)
        {
            reason = "";
            switch (command)
            {
                case PlaceBuilding b:
                    int k = buildings.IndexOf(b.kind);
                    if (k < 0) { reason = "unknown_kind"; return false; }
                    builds.Add(new Build { Id = nextId++, Kind = k, X = b.pos.x, Y = b.pos.y, Rot = b.rotation, Tower = b.kind.EndsWith("_tower"), HopperMax = b.kind.EndsWith("_tower") ? 10 : 0 });
                    buildingVersion++;
                    return true;
                case PlaceBelt belt:
                    if (belt.points.Count < 2) { reason = "bad_shape"; return false; }
                    var l = new Lane { InKind = -1, OutKind = -1, EndBuilding = 0 };
                    foreach (var p in belt.points) l.Pts.Add((p.x, p.y));
                    l.Cum = new float[l.Pts.Count];
                    for (int i = 1; i < l.Pts.Count; i++) l.Cum[i] = l.Cum[i - 1] + Math.Abs(l.Pts[i].x - l.Pts[i - 1].x) + Math.Abs(l.Pts[i].y - l.Pts[i - 1].y);
                    l.Length = l.Cum[l.Pts.Count - 1];
                    l.RefinerAt = -1;
                    lanes.Add(l);
                    beltVersion++;
                    return true;
                case Remove r:
                    for (int i = 0; i < builds.Count; i++)
                        if (builds[i].Id == r.id) { if (buildings[builds[i].Kind] == "hearthfire") { reason = "not_removable"; return false; } builds.RemoveAt(i); buildingVersion++; return true; }
                    reason = "no_target"; return false;
                case PlaceWall _:
                case SetTargetRule _:
                case SetRally _:
                case SetSpeed _:
                    return true;
                default:
                    reason = "unknown_command"; return false;
            }
        }

        public void Tick(List<WorldEvent> events)
        {
            tick++;
            phaseLeft -= Dt;
            if (phaseLeft <= 0)
            {
                phase = (byte)((phase + 1) % 3);
                if (phase == 0) day++;
                phaseLeft = phase == 0 ? DaySeconds : phase == 1 ? DuskSeconds : NightSeconds;
                events.Add(new WorldEvent { Type = EventTypes.PhaseChanged, Kind = phase });
            }
            TickLanes(events);
            TickEnemies(events);
            TickTowers(events);
            TickShots(events);
            TickHero();
        }

        void TickLanes(List<WorldEvent> events)
        {
            foreach (var l in lanes)
            {
                // The drill puts one item at the start when there is room (belts the player placed have no drill).
                if (l.InKind >= 0 && (tick % 14) == 0 && (l.Items.Count == 0 || l.Items[l.Items.Count - 1].s >= Spacing))
                    l.Items.Add((l.InKind, 0f));
                for (int i = 0; i < l.Items.Count; i++)
                {
                    var (k, s) = l.Items[i];
                    float limit = i == 0 ? l.Length : l.Items[i - 1].s - Spacing;
                    float ns = Math.Max(s, Math.Min(s + BeltSpeed * Dt, limit));
                    if (l.RefinerAt >= 0 && s < l.RefinerAt && ns >= l.RefinerAt) k = l.OutKind;
                    l.Items[i] = (k, ns);
                }
                if (l.InKind >= 0 && l.Items.Count > 0 && l.Items[0].s >= l.Length - 0.001f)
                {
                    var b = builds[l.EndBuilding];
                    if (!b.Tower || b.Hopper < b.HopperMax)
                    {
                        if (b.Tower) b.Hopper++;
                        events.Add(new WorldEvent { Type = EventTypes.ItemArrived, Id = b.Id, Kind = l.Items[0].kind, X = b.X, Y = b.Y });
                        l.Items.RemoveAt(0);
                    }
                }
            }
            // Towers no belt reaches get a refill now and then, so all four can shoot.
            if (tick % 30 == 0)
                for (int i = 2; i < builds.Count; i++) if (builds[i].Tower && builds[i].Hopper < builds[i].HopperMax) builds[i].Hopper++;
        }

        void TickEnemies(List<WorldEvent> events)
        {
            if (phase == 2)
            {
                spawnT += Dt;
                if (spawnT >= 0.4f)
                {
                    spawnT = 0;
                    foreach (var r in Map.Rifts) Spawn(r.x, r.y, rng.NextDouble() < 0.15 ? "husk" : "runner");
                }
            }
            for (int i = 0; i < high; i++)
            {
                if (!alive[i]) continue;
                float dx = -ex[i], dy = -ey[i];
                float d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d < 2.5f || phase == 0) { Kill(i, events, false); continue; }
                float speed = enemies[ekind[i]] == "husk" ? 1.6f : 3.5f;
                float wob = (float)Math.Sin(tick * 0.08f + i) * 0.4f;
                float vx = dx / d * speed + -dy / d * wob, vy = dy / d * speed + dx / d * wob;
                ex[i] += vx * Dt; ey[i] += vy * Dt;
                efacing[i] = (float)(Math.Atan2(vy, vx) * 180 / Math.PI);
            }
        }

        void Spawn(float x, float y, string kind)
        {
            int slot = -1;
            for (int i = 0; i < alive.Length; i++) if (!alive[i]) { slot = i; break; }
            if (slot < 0) return;
            alive[slot] = true; gen[slot]++;
            ekind[slot] = Math.Max(0, enemies.IndexOf(kind));
            ex[slot] = x + (float)(rng.NextDouble() * 6 - 3); ey[slot] = y + (float)(rng.NextDouble() * 6 - 3);
            emax[slot] = kind == "husk" ? 60 : 20; ehp[slot] = emax[slot]; estate[slot] = 0;
            if (slot + 1 > high) high = slot + 1;
        }

        void Kill(int i, List<WorldEvent> events, bool byShot)
        {
            alive[i] = false;
            if (byShot) events.Add(new WorldEvent { Type = EventTypes.Died, Id = gen[i] << 16 | i, Kind = ekind[i], Other = 1, X = ex[i], Y = ey[i] });
        }

        void TickTowers(List<WorldEvent> events)
        {
            foreach (var b in builds)
            {
                if (!b.Tower) continue;
                b.Shot -= Dt;
                if (b.Shot > 0 || b.Hopper == 0) continue;
                int best = -1; float bestD = 18 * 18;
                for (int i = 0; i < high; i++)
                {
                    if (!alive[i]) continue;
                    float dx = ex[i] - b.X, dy = ey[i] - b.Y, d = dx * dx + dy * dy;
                    if (d < bestD) { bestD = d; best = i; }
                }
                if (best < 0) continue;
                b.Shot = 0.6f;
                b.Hopper--;
                float tx = ex[best] - b.X, ty = ey[best] - b.Y, len = (float)Math.Sqrt(tx * tx + ty * ty);
                if (shots.Count < caps.Projectiles)
                    shots.Add((b.X, b.Y, tx / len, ty / len, best, 0, len / 18f));
                events.Add(new WorldEvent { Type = EventTypes.ShotFired, Id = b.Id, Kind = 0, X = b.X, Y = b.Y });
            }
        }

        void TickShots(List<WorldEvent> events)
        {
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                s.left -= Dt;
                // Steer toward the target while it lives.
                if (alive[s.target])
                {
                    float tx = ex[s.target] - s.x, ty = ey[s.target] - s.y, len = (float)Math.Sqrt(tx * tx + ty * ty);
                    if (len > 0.01f) { s.dx = tx / len; s.dy = ty / len; }
                    if (len < 0.8f) s.left = 0;
                }
                s.x += s.dx * 18 * Dt; s.y += s.dy * 18 * Dt;
                if (s.left <= 0)
                {
                    if (alive[s.target])
                    {
                        ehp[s.target] -= 10;
                        events.Add(new WorldEvent { Type = EventTypes.Hit, Id = gen[s.target] << 16 | s.target, Amount = 10, X = s.x, Y = s.y });
                        if (ehp[s.target] <= 0) Kill(s.target, events, true);
                    }
                    shots.RemoveAt(i);
                    continue;
                }
                shots[i] = s;
            }
        }

        void TickHero()
        {
            if (heroWait > 0) { heroWait -= Dt; return; }
            var (tx, ty) = heroStops[heroStop];
            float dx = tx - heroX, dy = ty - heroY, d = (float)Math.Sqrt(dx * dx + dy * dy);
            float step = 4.5f * Dt;
            if (d <= step)
            {
                heroX = tx; heroY = ty;
                heroStack = heroStop == 0 ? 10 : 0;
                heroWait = 1.5f;
                heroStop = (heroStop + 1) % heroStops.Length;
                return;
            }
            heroX += dx / d * step; heroY += dy / d * step;
            heroFacing = (float)(Math.Atan2(dy, dx) * 180 / Math.PI);
            if (tick % 10 == 0) Reveal(heroX, heroY, 14);
        }

        void Reveal(float x, float y, float r)
        {
            bool changed = false;
            int cx = (int)((x - fogOX) / fogCell), cy = (int)((y - fogOY) / fogCell), cr = (int)Math.Ceiling(r / fogCell);
            for (int j = Math.Max(0, cy - cr); j <= Math.Min(fogH - 1, cy + cr); j++)
                for (int i = Math.Max(0, cx - cr); i <= Math.Min(fogW - 1, cx + cr); i++)
                {
                    float px = fogOX + (i + 0.5f) * fogCell - x, py = fogOY + (j + 0.5f) * fogCell - y;
                    if (px * px + py * py <= r * r && fog[j * fogW + i] == 0) { fog[j * fogW + i] = 1; changed = true; }
                }
            if (changed) fogVersion++;
        }

        public void Fill(RenderSnapshot s)
        {
            s.Tick = tick; s.Day = day; s.Phase = phase; s.SecondsLeftInPhase = phaseLeft;
            s.Season = (byte)(day > 3 ? 1 : 0); s.SeasonName = day > 3 ? "winter" : "summer"; s.SeasonCount = 2; s.NightsInRun = 6; s.LakesFrozen = day > 3;
            Array.Copy(pile, s.Pile, pile.Length);
            s.HearthX = 0; s.HearthY = 0; s.HearthLevel = 1; s.HearthLit = true;
            s.HeroX = heroX; s.HeroY = heroY; s.HeroFacing = heroFacing; s.HeroHp01 = 1;
            s.HeroStackItem = heroStack > 0 ? heroItem : -1; s.HeroStackCount = heroStack;
            s.HeroState = (byte)(heroWait > 0 ? 0 : 1);

            var e = s.Enemies;
            e.High = high;
            for (int i = 0; i < high; i++)
            {
                e.Alive[i] = alive[i]; e.Generation[i] = gen[i]; e.Kind[i] = ekind[i];
                e.X[i] = ex[i]; e.Y[i] = ey[i]; e.Facing[i] = efacing[i]; e.Hp01[i] = emax[i] > 0 ? ehp[i] / emax[i] : 0; e.State[i] = estate[i]; e.Effects[i] = 0;
            }
            s.Units.High = 0;

            int n = Math.Min(shots.Count, s.ProjX.Length);
            for (int i = 0; i < n; i++) { var p = shots[i]; s.ProjX[i] = p.x; s.ProjY[i] = p.y; s.ProjDirX[i] = p.dx; s.ProjDirY[i] = p.dy; s.ProjKind[i] = p.kind; }
            s.ProjectileCount = n;

            int k = 0;
            foreach (var l in lanes)
                foreach (var (kind, d) in l.Items)
                {
                    if (k >= s.ItemX.Length) break;
                    var (x, y) = PointAt(l, d); var (dx, dy) = DirAt(l, d);
                    s.ItemX[k] = x; s.ItemY[k] = y; s.ItemPrevX[k] = x; s.ItemPrevY[k] = y; s.ItemDirX[k] = dx; s.ItemDirY[k] = dy; s.ItemKind[k] = kind; k++;
                }
            s.BeltItemCount = k;

            if (s.BeltVersion != beltVersion)
            {
                int b = 0;
                foreach (var l in lanes)
                    for (int i = 1; i < l.Pts.Count; i++)
                    {
                        float dx = l.Pts[i].x - l.Pts[i - 1].x, dy = l.Pts[i].y - l.Pts[i - 1].y;
                        byte side = (byte)(System.Math.Abs(dx) > System.Math.Abs(dy) ? (dx > 0 ? 1 : 3) : (dy > 0 ? 0 : 2));
                        s.BeltFromX[b] = l.Pts[i - 1].x; s.BeltFromY[b] = l.Pts[i - 1].y; s.BeltToX[b] = l.Pts[i].x; s.BeltToY[b] = l.Pts[i].y;
                        s.BeltPosX[b] = (l.Pts[i - 1].x + l.Pts[i].x) / 2f; s.BeltPosY[b] = (l.Pts[i - 1].y + l.Pts[i].y) / 2f;
                        s.BeltOut[b] = side; s.BeltIn[b] = (byte)((side + 2) % 4); b++;
                    }
                s.BeltCount = b; s.BeltVersion = beltVersion;
            }

            s.BuildingVersion = buildingVersion; s.BuildingCount = builds.Count;
            for (int i = 0; i < builds.Count; i++)
            {
                var b = builds[i];
                s.BuildingId[i] = b.Id; s.BuildingKind[i] = b.Kind; s.BuildingRotation[i] = b.Rot;
                s.BuildingHopper[i] = b.Hopper; s.BuildingHopperMax[i] = b.HopperMax;
                s.BuildingX[i] = b.X; s.BuildingY[i] = b.Y; s.BuildingHp01[i] = 1; s.BuildingProgress[i] = 0;
            }

            if (s.FogVersion != fogVersion || s.Fog.Length != fog.Length)
            {
                s.FogVersion = fogVersion; s.FogWidth = fogW; s.FogHeight = fogH; s.FogCell = fogCell; s.FogOriginX = fogOX; s.FogOriginY = fogOY;
                if (s.Fog.Length != fog.Length) s.Fog = new byte[fog.Length];
                Array.Copy(fog, s.Fog, fog.Length);
            }
        }
    }
}
