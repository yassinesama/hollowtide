using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Hollowtide.UI.Test
{
    // A stand in for the real sim, so the UI can be built and tried before the sim exists.
    // It fills a UiState with an example base, says yes or no to commands with the same reason
    // strings the sim uses, prints every command it gets, and runs a toy clock with a toy night.
    // None of these rules are the game's rules: they only exist to make the UI testable.
    public class FakeGame : IUiGame
    {
        public UiState State { get; } = new UiState();
        public float RevealRadius = 45f;
        readonly UiCatalog catalog;
        int nextId = 100;
        float spawnTimer, shootTimer, refillTimer;
        public bool Frozen;   // the screenshot run stops the toy world so pictures are repeatable

        public const float DaySeconds = 120f, DuskSeconds = 20f, NightSeconds = 120f;

        public FakeGame(UiCatalog catalog)
        {
            this.catalog = catalog;
            var s = State;
            s.clock.day = 2; s.clock.phase = UiPhase.Day; s.clock.secondsLeftInPhase = 74f; s.clock.speed = 1;
            foreach (var (k, n) in new[] { ("wood", 120), ("stone", 18), ("iron", 30), ("iron_ore", 6), ("coal", 12), ("lapis", 9), ("arrow", 40) }) s.pile[k] = n;
            s.hearthfire = new UiHearthfire { pos = Vector2.zero, level = 2, lit = true, hp = 100, maxHp = 100 };

            Node("woods", -11, 5, 3f); Node("quarry", 9, 9, 2.5f); Node("iron", 13, -7, 2f); Node("coal", -8, -11, 2f); Node("lapis", -17, -4, 2f);

            var drill = Building("drill", 13, -7);
            var forge = Building("forge", 13, -1);
            var tower = Building("arrow_tower", 2, 12); Hopper(tower, "arrow", 7); tower.fedPercent = 64;
            var flame = Building("flame_tower", 9, 14); Hopper(flame, "coal", 0); flame.fedPercent = 0;
            var frost = Building("frost_tower", -6, 13); Hopper(frost, "lapis", 10); frost.fedPercent = 100; frost.targetRule = UiTargetRule.Strongest;
            Building("storehouse", -4, -7);
            var barracks = Building("barracks", -13, 11); Hopper(barracks, "iron", 4); barracks.hasRally = true; barracks.rally = new Vector2(-6, 18);
            frost.hp = 90; // damaged, shows a health bar
            Belt(new Vector2(13, -6), new Vector2(13, -2));
            Belt(new Vector2(13, 0), new Vector2(13, 6), new Vector2(2, 6), new Vector2(2, 11));
            Belt(new Vector2(-4, -5.5f), new Vector2(-4, 2), new Vector2(-6, 2), new Vector2(-6, 12));
            Wall("palisade", new Vector2(-10, 18), new Vector2(12, 18), 60, 100);
            Wall("stone", new Vector2(12, 18), new Vector2(12, 12), 400, 400);

            s.outposts.Add(new UiOutpost { id = nextId++, pos = new Vector2(0, 28), radius = 20 });
            var north = new UiRift { id = nextId++, pos = new Vector2(2, 44), visible = true };
            north.nextWave.Add(new UiWaveEntry { enemyKind = "runner", count = 14 });
            north.nextWave.Add(new UiWaveEntry { enemyKind = "ice_elemental", count = 3 });
            s.rifts.Add(north);
            s.rifts.Add(new UiRift { id = nextId++, pos = new Vector2(-6, -52), visible = false });

            AddUnit("archer", new Vector2(4, 15), 30, 30);
            AddUnit("archer", new Vector2(-2, 15.5f), 18, 30);
            s.stats["enemiesKilled"] = 0; s.stats["itemsProduced"] = 0; s.stats["towersLost"] = 0;
        }

        // ----- example data helpers -----

        void Node(string kind, float x, float y, float r) => State.nodes.Add(new UiNode { id = nextId++, kind = kind, pos = new Vector2(x, y), radius = r, remaining = 200 });

        UiBuilding Building(string kind, float x, float y, int rot = 0)
        {
            var b = new UiBuilding { id = nextId++, kind = kind, pos = new Vector2(x, y), rotation = rot, hp = 200, maxHp = 200 };
            State.buildings.Add(b);
            return b;
        }

        static void Hopper(UiBuilding b, string item, int count) { b.hasHopper = true; b.hopper.item = item; b.hopper.count = count; b.hopper.max = 10; }

        void Belt(params Vector2[] pts) { for (int i = 1; i < pts.Length; i++) State.belts.Add(new UiBelt { id = nextId++, from = pts[i - 1], to = pts[i] }); }

        void Wall(string kind, Vector2 a, Vector2 b, float hp, float max) => State.walls.Add(new UiWall { id = nextId++, kind = kind, from = a, to = b, hp = hp, maxHp = max });

        void AddUnit(string kind, Vector2 p, float hp, float max)
        {
            State.units[State.unitCount++] = new UiActor { id = nextId++, kind = kind, pos = p, hp = hp, maxHp = max, targetRule = UiTargetRule.ClosestToHearthfire };
        }

        public void AddEnemy(string kind, Vector2 p, float hp, float max)
        {
            if (State.enemyCount < State.enemies.Length)
                State.enemies[State.enemyCount++] = new UiActor { id = nextId++, kind = kind, pos = p, hp = hp, maxHp = max };
        }

        public void SetPhase(UiPhase phase, float secondsLeft)
        {
            State.clock.phase = phase; State.clock.secondsLeftInPhase = secondsLeft;
        }

        // ----- the door -----

        public bool TryCheck(UiCommand c, out UiResult result) { result = Judge(c, false); return true; }

        // Like the real bridge, the answer comes back a little later, not at once.
        public float AnswerDelay = 0.15f;
        readonly List<(float due, UiCommand cmd, System.Action<UiResult> done)> queue = new List<(float, UiCommand, System.Action<UiResult>)>();

        public void Send(UiCommand c, System.Action<UiResult> done)
        {
            Debug.Log("[fake game] sent " + Describe(c));
            queue.Add((Time.unscaledTime + AnswerDelay, c, done));
        }

        // Runs the commands whose time has come, in the order they were sent.
        public void Answer(bool all = false)
        {
            while (queue.Count > 0 && (all || queue[0].due <= Time.unscaledTime))
            {
                var (_, c, done) = queue[0];
                queue.RemoveAt(0);
                var r = Judge(c, true);
                Debug.Log("[fake game] " + Describe(c) + " -> " + (r.ok ? "ok" : r.reason));
                done?.Invoke(r);
            }
        }

        static string P(Vector2 v) => "(" + v.x.ToString("0.#") + ", " + v.y.ToString("0.#") + ")";

        public static string Describe(UiCommand c)
        {
            switch (c)
            {
                case PlaceBuilding b: return "PlaceBuilding " + b.kind + " at " + P(b.pos) + " rotation " + b.rotation;
                case PlaceBelt b: { var sb = new StringBuilder("PlaceBelt"); foreach (var p in b.points) sb.Append(' ').Append(P(p)); return sb.ToString(); }
                case PlaceSplitter s: return "PlaceSplitter at " + P(s.pos) + " rotation " + s.rotation;
                case PlaceWall w: return "PlaceWall " + w.kind + " " + P(w.from) + " to " + P(w.to);
                case Remove r: return "Remove " + r.id;
                case SetTargetRule t: return "SetTargetRule " + t.id + " " + t.rule;
                case SetRally r: return "SetRally " + r.barracksId + " " + P(r.pos);
                case SetSpeed s: return "SetSpeed " + s.speed;
            }
            return c.GetType().Name;
        }

        UiResult Pay(Dictionary<string, int> cost, float times, bool commit)
        {
            foreach (var kv in cost)
                if (State.Pile(kv.Key) < Mathf.CeilToInt(kv.Value * times)) return UiResult.No("not_enough_" + kv.Key);
            if (commit) foreach (var kv in cost) State.pile[kv.Key] = State.Pile(kv.Key) - Mathf.CeilToInt(kv.Value * times);
            return UiResult.Ok;
        }

        bool InsideBuilding(Vector2 p, float margin, out UiBuilding hit)
        {
            foreach (var b in State.buildings)
            {
                float half = (catalog.Row(b.kind)?.size ?? 2f) / 2f + margin;
                if (Mathf.Abs(p.x - b.pos.x) < half && Mathf.Abs(p.y - b.pos.y) < half) { hit = b; return true; }
            }
            hit = null;
            return false;
        }

        UiResult Footprint(Vector2 p, float size, bool isDrill)
        {
            if (p.magnitude > RevealRadius) return UiResult.No("out_of_fog");
            if (p.magnitude < 2.5f + size / 2f) return UiResult.No("blocked");
            UiNode onNode = null;
            foreach (var n in State.nodes)
            {
                float d = (n.pos - p).magnitude;
                if (isDrill && d <= n.radius) onNode = n;
                else if (d < n.radius + size / 2f) return UiResult.No("blocked");
            }
            if (isDrill && onNode == null) return UiResult.No("not_a_node");
            foreach (var b in State.buildings)
            {
                float other = catalog.Row(b.kind)?.size ?? 2f;
                if (Mathf.Abs(p.x - b.pos.x) < (size + other) / 2f && Mathf.Abs(p.y - b.pos.y) < (size + other) / 2f)
                    return UiResult.No(isDrill && b.kind == "drill" ? "blocked" : "blocked");
            }
            return UiResult.Ok;
        }

        UiResult Line(List<Vector2> pts, bool isBelt)
        {
            for (int i = 1; i < pts.Count; i++)
            {
                var a = pts[i - 1]; var b = pts[i];
                if (Mathf.Abs(a.x - b.x) > 0.01f && Mathf.Abs(a.y - b.y) > 0.01f) return UiResult.No("bad_shape");
                float len = (b - a).magnitude;
                for (float t = 0; t <= len; t += 0.25f)
                {
                    var p = Vector2.Lerp(a, b, len > 0 ? t / len : 0);
                    if (p.magnitude > RevealRadius) return UiResult.No("out_of_fog");
                    bool nearEnd = (p - pts[0]).magnitude < 0.6f || (p - pts[pts.Count - 1]).magnitude < 0.6f;
                    if (InsideBuilding(p, -0.2f, out _) && !(isBelt && nearEnd)) return UiResult.No("blocked");
                    if (p.magnitude < 2.5f) return UiResult.No("blocked");
                }
            }
            return UiResult.Ok;
        }

        static float Length(List<Vector2> pts) { float l = 0; for (int i = 1; i < pts.Count; i++) l += (pts[i] - pts[i - 1]).magnitude; return l; }

        UiResult Judge(UiCommand c, bool commit)
        {
            switch (c)
            {
                case PlaceBuilding b:
                {
                    var row = catalog.Row(b.kind);
                    if (row == null) return UiResult.No("unknown_kind");
                    var r = Footprint(b.pos, row.size, b.kind == "drill");
                    if (!r.ok) return r;
                    r = Pay(row.cost, 1, commit);
                    if (!r.ok || !commit) return r;
                    var nb = Building(b.kind, b.pos.x, b.pos.y, b.rotation);
                    nb.hp = nb.maxHp = 200;
                    if (row.showsHopper) Hopper(nb, null, 0);
                    if (row.hasRally) { nb.hasRally = true; nb.rally = b.pos + new Vector2(0, 4); }
                    return r;
                }
                case PlaceSplitter sp:
                {
                    var row = catalog.Row("splitter");
                    var r = Footprint(sp.pos, row.size, false);
                    if (!r.ok) return r;
                    r = Pay(row.cost, 1, commit);
                    if (r.ok && commit) Building("splitter", sp.pos.x, sp.pos.y, sp.rotation);
                    return r;
                }
                case PlaceBelt pb:
                {
                    if (pb.points.Count < 2) return UiResult.No("bad_shape");
                    var r = Line(pb.points, true);
                    if (!r.ok) return r;
                    r = Pay(catalog.Row("belt").cost, Length(pb.points), commit);
                    if (r.ok && commit) Belt(pb.points.ToArray());
                    return r;
                }
                case PlaceWall w:
                {
                    var row = catalog.Row(w.kind);
                    if (row == null) return UiResult.No("unknown_kind");
                    var r = Line(new List<Vector2> { w.from, w.to }, false);
                    if (!r.ok) return r;
                    r = Pay(row.cost, row.costIsPerMetre ? (w.to - w.from).magnitude : 1, commit);
                    if (r.ok && commit) Wall(w.kind, w.from, w.to, w.kind == "stone" ? 400 : 100, w.kind == "stone" ? 400 : 100);
                    return r;
                }
                case Remove rm: return RemoveThing(rm.id, commit);
                case SetTargetRule t:
                {
                    var b = State.buildings.Find(x => x.id == t.id);
                    if (b != null) { if (commit) b.targetRule = t.rule; return UiResult.Ok; }
                    for (int i = 0; i < State.unitCount; i++)
                        if (State.units[i].id == t.id) { if (commit) State.units[i].targetRule = t.rule; return UiResult.Ok; }
                    return UiResult.No("no_target");
                }
                case SetRally ra:
                {
                    var b = State.buildings.Find(x => x.id == ra.barracksId);
                    if (b == null) return UiResult.No("no_target");
                    if (commit) { b.hasRally = true; b.rally = ra.pos; }
                    return UiResult.Ok;
                }
                case SetSpeed sp:
                    if (commit) State.clock.speed = Mathf.Clamp(sp.speed, 0, 3);
                    return UiResult.Ok;
            }
            return UiResult.No("unknown_kind");
        }

        UiResult RemoveThing(int id, bool commit)
        {
            var refund = new Dictionary<string, int>();
            void Add(Dictionary<string, int> cost, float times) { foreach (var kv in cost) refund[kv.Key] = Mathf.CeilToInt(kv.Value * times); }
            int bi = State.buildings.FindIndex(x => x.id == id);
            if (bi >= 0)
            {
                var row = catalog.Row(State.buildings[bi].kind);
                if (row != null) Add(row.cost, 1);
                if (commit) State.buildings.RemoveAt(bi);
            }
            else
            {
                int li = State.belts.FindIndex(x => x.id == id);
                int wi = State.walls.FindIndex(x => x.id == id);
                if (li >= 0) { Add(catalog.Row("belt").cost, (State.belts[li].to - State.belts[li].from).magnitude); if (commit) State.belts.RemoveAt(li); }
                else if (wi >= 0)
                {
                    var w = State.walls[wi]; var row = catalog.Row(w.kind);
                    if (row != null) Add(row.cost, row.costIsPerMetre ? (w.to - w.from).magnitude : 1);
                    if (commit) State.walls.RemoveAt(wi);
                }
                else return UiResult.No("not_removable");
            }
            if (commit) foreach (var kv in refund) State.pile[kv.Key] = State.Pile(kv.Key) + kv.Value;
            return new UiResult { ok = true, refund = refund };
        }

        // ----- a toy world so the screen moves -----

        public void Tick(float dt)
        {
            Answer();
            var s = State;
            if (Frozen || s.result != UiRunResult.Playing) return;
            dt *= s.clock.speed;
            if (dt <= 0) return;
            var c = s.clock;
            c.secondsLeftInPhase -= dt;
            if (c.secondsLeftInPhase <= 0)
            {
                if (c.phase == UiPhase.Day) SetPhase(UiPhase.Dusk, DuskSeconds);
                else if (c.phase == UiPhase.Dusk) SetPhase(UiPhase.Night, NightSeconds);
                else
                {
                    c.day++;
                    if (c.day > 6) { s.result = UiRunResult.Won; return; }
                    c.season = c.day > 3 ? UiSeason.Winter : UiSeason.Summer;
                    SetPhase(UiPhase.Day, DaySeconds);
                }
            }

            refillTimer -= dt;
            if (refillTimer <= 0)
            {
                refillTimer = 2f;
                foreach (var b in s.buildings)
                    if (b.hasHopper && b.kind != "flame_tower" && b.hopper.count < b.hopper.max) { b.hopper.count++; s.stats["itemsProduced"]++; }
            }

            if (c.phase != UiPhase.Night) return;
            spawnTimer -= dt;
            if (spawnTimer <= 0)
            {
                spawnTimer = 1.5f;
                var rift = s.rifts[0];
                AddEnemy(Random.value < 0.8f ? "runner" : "ice_elemental", rift.pos + new Vector2(Random.Range(-3f, 3f), 0), 30, 30);
            }
            for (int i = 0; i < s.enemyCount; i++)
            {
                var e = s.enemies[i];
                e.pos = Vector2.MoveTowards(e.pos, s.hearthfire.pos, 2.5f * dt);
                s.enemies[i] = e;
            }
            shootTimer -= dt;
            if (shootTimer <= 0)
            {
                shootTimer = 0.7f;
                foreach (var b in s.buildings)
                {
                    var row = catalog.Row(b.kind);
                    if (row == null || !row.isTower || b.hopper.count <= 0) continue;
                    for (int i = 0; i < s.enemyCount; i++)
                        if ((s.enemies[i].pos - b.pos).magnitude < 10f) { s.enemies[i].hp -= 8; b.hopper.count--; break; }
                }
            }
            for (int i = s.enemyCount - 1; i >= 0; i--)
            {
                var e = s.enemies[i];
                bool atFire = e.pos.magnitude < 2.5f;
                if (atFire) { s.hearthfire.hp -= 10; }
                if (e.hp <= 0 || atFire)
                {
                    if (e.hp <= 0) s.stats["enemiesKilled"]++;
                    s.enemies[i] = s.enemies[--s.enemyCount];
                }
            }
            if (s.hearthfire.hp <= 0) { s.hearthfire.lit = false; s.result = UiRunResult.Lost; }
        }
    }
}
