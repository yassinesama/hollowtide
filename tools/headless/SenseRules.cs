#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 21 Nov (his ask: lazy and average bots, "verify they make sense"): five plain rules a sensible player keeps, checked at each dusk
    /// from the game's own answers (the building lights the player sees, the rules' own reach and sight, the pile's counts).
    ///   near     every building except camps and mines stands within 30 m of the fire (camps and mines go where the trees and rocks are, 45 m)
    ///   fed      every tower has shots (its light is not "no shots" or "no belt")
    ///   belts    no camp or maker is stuck with its output going nowhere (its light is not "output full" or "no belt")
    ///   faces    every tower reaches and sees at least one point of the monsters' road
    ///   spends   by dusk it has spent at least half of what came into the pile since dawn, or holds under 150 wood and planks
    /// 22 Nov (his rules after the strong bot's replay, card bot-rules; DESIGN.md): two more, each a hard limit for every bot and every search.
    ///   safe     a lumber camp stands out of an archer's shot of every bit of road the monsters walk before they meet a wall (inside the
    ///            walls and out of archer range), unless no free spot with trees like that exists within 45 m of the fire
    ///   counter  a tower that pierces shield domes (the ballista) stands only once a tank has come or comes tonight or the next night
    ///            (a tank: a monster of 300 life or more); a night whose wave is a crowd of runners has a tower that aims at the thickest
    ///            group (the volley tower) standing at its dusk
    ///   trunk    "one belt, or just a few": TrunkLines separate belt lines at most plus one per TowersPerLine towers, and PiecesPerFeeder
    ///            belt pieces per camp, mine and maker
    ///   guarded  every belt piece is out of an archer's shot of the open road, or in a tower's reach
    ///   grove    every lumber camp has TreesPerCamp trees of its own share in reach (a tree two camps reach is half each, a bare one
    ///            counts since it grows back), and none stands on a grove cut bare (every tree in its reach empty)
    ///   stone    from the first night a monster that burns wood comes: no wooden wall stands, every tower that has a stone step has taken
    ///            it, and half the towers or more shoot stone ammo
    /// 22 Nov evening (his chat, DESIGN.md 4202db24; cards night-repair and archer-snipers): two more hard ones.
    ///   repair   nothing is left wrecked or under HurtShare of its life into the night when the pile could have mended it by day
    ///            (repair at night is 10 to 15 times slower)
    ///   snipe    on a night that sends archers, half the towers that reach furthest up the road are arrow towers set to shoot archers first
    /// 23 Nov (map: the rules bot's night 1 on seeds 2 and 9, its day 1 wood spent before the first camp): one more hard one.
    ///   opening  a lumber camp of ours stands at the first dusk (the bots keep the first camp's wood: FirstCampWood)
    /// Each broken rule is one line "rule: what, where".
    /// </summary>
    public static class SenseRules
    {
        public static readonly string[] Names = { "near", "fed", "belts", "faces", "spends", "safe", "counter", "trunk", "guarded" };
        /// <summary>His rules (22 Nov): a search may never trade these for a score; they come before every other measure.</summary>
        public static readonly string[] Hard = { "safe", "counter", "trunk", "guarded", "stone", "grove", "repair", "snipe", "opening" };
        /// <summary>repair: a building or wall under this share of its life at nightfall counts as left hurt (his "repair by day"); half, since a
        /// day monster's last blow before nightfall nicks what was just mended (the bots mend from RepairBelow).</summary>
        public const float HurtShare = 0.5f, RepairBelow = 0.6f;
        /// <summary>snipe: on an archer night this many towers furthest up the road are arrow towers shooting archers first, one more per ArchersPerSniper archers, SnipersAtMost in all.</summary>
        public const int SnipersAtLeast = 2, ArchersPerSniper = 6, SnipersAtMost = 5;
        /// <summary>His "tree regrow and the max amount of lumberjack around a place": a camp's own share of the trees in its reach (a tree two camps reach counts half to each), bare ones included since they grow back.</summary>
        public const float TreesPerCamp = 4f;   // 23 Nov, his "4 trees ... it's the minimum !": a camp only with 4 trees of its own; was 3.5   // his "about 4 trees per lumberjack"; his own camps that held 5 nights have 3.5 (22 Nov)
        /// <summary>
        /// His "one belt, or just a few": this many separate belt lines at most (a line: belt pieces that touch), plus one for every
        /// TowersPerLine towers standing (22 Nov: a flat 3 made the first search cut the strong plan to 18 moves and fall on night 2).
        /// </summary>
        public const int TrunkLines = 3, TowersPerLine = 4;
        /// <summary>And this many belt pieces at most for each camp, mine and maker standing (a trunk they join, not a belt each).</summary>
        public const int PiecesPerFeeder = 12;
        /// <summary>A tank: a monster of this much life or more (the shield husk 600, the ram 400, every boss; runners 60 to 120).</summary>
        public const float TankLife = 300;
        /// <summary>A crowd of runners: this many ground monsters under tank life in one night.</summary>
        public const int Crowd = 10;
        /// <summary>A camp never needs to stand further than this from any road point to be out of reach, whatever the archers.</summary>
        const float MinGap = 6;

        /// <summary>How far the furthest shooting monster reaches from its centre (its range plus its size), MinGap at least.</summary>
        public static float ArcherReach(Sim sim)
        {
            var T = sim.Content.Tables;
            int archer = T.EnemyClasses.IndexOf("archer");
            float r = MinGap;
            for (int e = 0; e < T.Enemies.Count; e++)
                if (((GameEnemyKind)T.Enemies[e]).Class == archer) r = Math.Max(r, T.Enemies[e].AttackRange + T.Enemies[e].Radius);
            return r;
        }

        /// <summary>
        /// The road the monsters walk before they meet a wall: on each live road, the points from the rift up to the first wall it crosses
        /// (a wall piece within 0.75 m of a step), one point a metre. walls: the wall pieces standing (their two ends).
        /// </summary>
        public static List<Vec2> OpenRoad(Sim sim, IEnumerable<(Vec2 a, Vec2 b)> walls, ICollection<int>? live)
        {
            var mids = walls.Select(w => (w.a + w.b) * 0.5f).ToList();
            var open = new List<Vec2>(); var fire = sim.State.Hearthfire.Pos;
            foreach (var r in sim.State.EnemyRoad)
            {
                if (live != null && !live.Contains(r.RiftId)) continue;
                for (int i = 1; i < r.Points.Count; i++)
                {
                    var a = r.Points[i - 1]; var b = r.Points[i];
                    if (mids.Any(m => DistToStep(m, a, b) <= 0.75f)) break;
                    int n = Math.Max(1, (int)Vec2.Dist(a, b));
                    for (int k = 0; k < n; k++) { var q = a + (b - a) * (k / (float)n); if (Vec2.Dist(q, fire) <= 70) open.Add(q); }   // past 70 m no building of ours is near
                }
            }
            return open;
        }

        static float DistToStep(Vec2 p, Vec2 a, Vec2 b)
        {
            var ab = b - a; float l = ab.x * ab.x + ab.y * ab.y;
            float t = l <= 0 ? 0 : Math.Clamp(((p.x - a.x) * ab.x + (p.y - a.y) * ab.y) / l, 0f, 1f);
            return Vec2.Dist(p, a + ab * t);
        }

        /// <summary>The wall pieces standing now.</summary>
        public static List<(Vec2, Vec2)> WallsStanding(Sim sim)
        {
            var w = sim.World; var list = new List<(Vec2, Vec2)>();
            for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) list.Add((w.Walls.items[s].From, w.Walls.items[s].To));
            return list;
        }

        /// <summary>Separate belt lines (groups of belt pieces that touch side by side) and belt pieces, standing now.</summary>
        public static (int lines, int pieces) BeltLines(Sim sim)
        {
            var w = sim.World;   // belt tiles lie on whole metres
            var at = new Dictionary<(int, int), int>(); var parent = new List<int>();
            (int, int) Key(Vec2 p) => ((int)Math.Floor(p.x), (int)Math.Floor(p.y));
            int Root(int i) { while (parent[i] != i) i = parent[i] = parent[parent[i]]; return i; }
            for (int s = 0; s < w.BeltPieces.High; s++)
                if (w.BeltPieces.IsAlive(s)) { at[Key(w.BeltPieces.items[s].Pos)] = parent.Count; parent.Add(parent.Count); }
            int pieces = parent.Count;
            // 22 Nov (his own lanes read as 20 to 43 lines): a junction, overflow, gate or filter on a line joins its pieces, it does not split them
            var T = sim.Content.Tables;
            for (int s = 0; s < w.Buildings.High; s++)
                if (w.Buildings.IsAlive(s) && !w.Buildings.Items[s].Wrecked && T.Buildings[w.Buildings.Items[s].Kind].Name.StartsWith("belt_") && at.TryAdd(Key(w.Buildings.Items[s].Pos), parent.Count)) parent.Add(parent.Count);
            foreach (var kv in at)
                foreach (var (dx, dy) in new[] { (1, 0), (0, 1) })
                    if (at.TryGetValue((kv.Key.Item1 + dx, kv.Key.Item2 + dy), out int j)) parent[Root(kv.Value)] = Root(j);
            // belts that end in the fire feed one pile: they are one trunk (his camps each run a short belt into the fire)
            int fireSlot = -1, firstIntoFire = -1;
            sim.World.Buildings.TryResolve(sim.State.Hearthfire.Id, out fireSlot);
            for (int s = 0; s < w.BeltPieces.High; s++)
            {
                if (!w.BeltPieces.IsAlive(s)) continue;
                var q = w.BeltPieces.items[s];
                if (q.NextType == BeltNext.Building && q.NextSlot == fireSlot)
                {
                    int me = at[Key(q.Pos)];
                    if (firstIntoFire < 0) firstIntoFire = me; else parent[Root(me)] = Root(firstIntoFire);
                }
            }
            var roots = new HashSet<int>();
            for (int i = 0; i < pieces; i++) roots.Add(Root(i));
            return (roots.Count, pieces);
        }

        /// <summary>The camp at this spot is safe: out of reach of every point of the open road.</summary>
        public static bool CampSafe(Vec2 at, List<Vec2> openRoad, float reach) => openRoad.All(p => Vec2.Dist(p, at) > reach);

        /// <summary>The trees left standing, by position (bare: those cut to nothing too, which grow back).</summary>
        public static List<Vec2> Trees(Sim sim, bool bare = false)
        {
            var st = sim.State; var list = new List<Vec2>();
            for (int i = 0; i < st.Nodes.High; i++)
                if (st.Nodes.IsAlive(i) && st.Nodes.Items[i].Kind >= 0 && (bare || st.Nodes.Items[i].Remaining >= 1) && st.NodeKindName(st.Nodes.Items[i].Kind) == "woods") list.Add(st.Nodes.Items[i].Pos);
            return list;
        }

        /// <summary>A camp at "at" among the other camps: its share of the trees in its reach (a tree n camps reach counts 1/n).</summary>
        public static float GroveShare(Vec2 at, List<Vec2> trees, List<Vec2> otherCamps, float radius)
        {
            float share = 0;
            foreach (var t in trees)
            {
                if (Vec2.Dist(t, at) > radius) continue;
                int n = 1;
                foreach (var c in otherCamps) if (Vec2.Dist(t, c) <= radius) n++;
                share += 1f / n;
            }
            return share;
        }

        /// <summary>The monsters' roads are worked out (they are not in the first moments of a game); a bot reads none before.</summary>
        public static bool RoadsKnown(Sim sim) => sim.State.EnemyRoad.Count > 0 && sim.State.EnemyRoad.Any(r => r.Points.Count > 1);

        /// <summary>The wood the first lumber camp needs while no camp stands (nothing else may take the pile under it); null once one stands.</summary>
        public static int? FirstCampWood(Sim sim)
        {
            if (Camps(sim).Count > 0) return null;
            var T = sim.Content.Tables; int k = T.FindBuilding("lumber_camp");
            return k < 0 ? null : T.Buildings[k].Cost.Count(sim.State.ItemIndex("wood"));
        }

        /// <summary>The lumber camps standing, by position.</summary>
        public static List<Vec2> Camps(Sim sim)
        {
            var w = sim.World; int k = sim.Content.Tables.FindBuilding("lumber_camp"); var list = new List<Vec2>();
            for (int s = 0; s < w.Buildings.High; s++) if (w.Buildings.IsAlive(s) && !w.Buildings.items[s].Wrecked && w.Buildings.items[s].Kind == k) list.Add(w.Buildings.items[s].Pos);
            return list;
        }

        /// <summary>
        /// The safe spot for a lumber camp with the most trees in its reach (at least minTrees), nearest "near" among those, within
        /// "within" metres of near and 45 m of the fire, where the rules let one stand now; null when there is none.
        /// </summary>
        public static Vec2? SafeCampSpot(Sim sim, Vec2 near, float within, float minTrees, List<Vec2> openRoad, float reach, List<Vec2>? trees = null)
        {
            var T = sim.Content.Tables; var w = sim.World;
            int k = T.FindBuilding("lumber_camp");
            float radius = T.Buildings[k].WorkRadius;
            trees ??= Trees(sim, true);   // 22 Nov (his grove rule): bare trees count, they grow back; a tree other camps reach is shared
            var camps = Camps(sim);
            var fire = sim.State.Hearthfire.Pos;
            Vec2? best = null; float bestTrees = minTrees - 0.01f; float bestD = float.MaxValue;
            float step = within > 20 ? 2f : 1f;   // a wide look steps 2 m: the check needs only whether one exists
            var near2 = trees.Where(t => Vec2.Dist(t, near) <= within + radius).ToList();
            for (float dy = -within; dy <= within; dy += step)
                for (float dx = -within; dx <= within; dx += step)
                {
                    var p = sim.SnapBuilding(near + new Vec2(dx, dy), k, 0);   // FTT-389: its width and depth
                    float d = Vec2.Dist(p, near);
                    if (d > within || Vec2.Dist(p, fire) > 45) continue;
                    int raw = 0;
                    foreach (var t in near2) if (Vec2.Dist(t, p) <= radius) raw++;
                    if (raw < bestTrees) continue;
                    float n = GroveShare(p, near2, camps, radius);
                    if (n < bestTrees || (Math.Abs(n - bestTrees) < 0.01f && d >= bestD)) continue;
                    if (!CampSafe(p, openRoad, reach) || w.CheckBuilding(k, p, out _) != null) continue;
                    best = p; bestTrees = n; bestD = d;
                }
            return best;
        }

        /// <summary>The monsters of a night (its wave and its boss), by kind, with their counts.</summary>
        public static List<(EnemyKind kind, int count)> WaveOf(Sim sim, int night)
        {
            var T = sim.Content.Tables;
            var rows = sim.ComingWave(night, out int boss).Where(r => r.Enemy >= 0 && r.Count > 0).Select(r => (T.Enemies[r.Enemy], r.Count)).ToList();
            if (boss >= 0) rows.Add((T.Enemies[boss], 1));
            return rows;
        }

        /// <summary>A tank comes on some night up to this one (a monster of TankLife or more).</summary>
        public static bool TankBy(Sim sim, int night)
        {
            for (int n = 1; n <= night; n++) if (WaveOf(sim, n).Any(x => x.kind.Hp >= TankLife)) return true;
            return false;
        }

        /// <summary>
        /// The first night (up to 30) that sends two or more monsters that burn wood (their breath sets things alight); 99 when none. A lone
        /// one (the abbey's weak dragon of night 4) is not yet the night stone becomes a must: his "from night 7 or 8".
        /// </summary>
        public static int BurnNight(Sim sim)
        {
            for (int n = 1; n <= 30; n++) if (WaveOf(sim, n).Where(x => x.kind.BreathLength > 0 && x.kind.BreathBurnPerSecond > 0).Sum(x => x.count) >= 2) return n;
            return 99;
        }

        /// <summary>This night's wave is a crowd of runners: Crowd or more ground monsters under tank life.</summary>
        public static bool RunnerNight(Sim sim, int night) => WaveOf(sim, night).Where(x => x.kind.Hp < TankLife && !x.kind.Flies).Sum(x => x.count) >= Crowd;

        /// <summary>The camp and counter rules at this dusk, one line per break.</summary>
        public static List<string> CheckHard(Sim sim, int night, ICollection<int>? live)
        {
            var bad = new List<string>();
            var w = sim.World; var T = sim.Content.Tables;
            if (night == 1 && Camps(sim).Count == 0) bad.Add("opening: no lumber camp stands at the first dusk");
            float reach = ArcherReach(sim);
            var open = OpenRoad(sim, WallsStanding(sim), live);
            List<Vec2>? trees = null;
            bool tankSoon = TankBy(sim, night + 1), densest = false;
            Vec2? safeSpot = null; bool looked = false;
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                ref readonly var b = ref w.Buildings.items[s];
                if (b.Wrecked) continue;
                var k = (GameBuildingKind)T.Buildings[b.Kind];
                string at = $"{k.Name} at ({b.Pos.x:0},{b.Pos.y:0})";
                if (k.Role == BuildingRole.Tower && k.AimDensest) densest = true;
                if (k.Role == BuildingRole.Tower && k.PiercesDome && !tankSoon) bad.Add($"counter: {at} stands on dusk {night} and no tank comes by night {night + 1}");
                if (k.Name == "lumber_camp" && !CampSafe(b.Pos, open, reach))
                {
                    if (!looked) { trees = Trees(sim, true); safeSpot = SafeCampSpot(sim, sim.State.Hearthfire.Pos, 45, TreesPerCamp, open, reach, trees); looked = true; }
                    if (safeSpot is Vec2 sp) bad.Add($"safe: {at} is within {reach:0} m of the road before the walls, and ({sp.x:0},{sp.y:0}) was free and safe");
                }
            }
            if (!densest && RunnerNight(sim, night)) bad.Add($"counter: night {night} sends a crowd of runners and no volley tower stands");
            // his belt rules: one trunk or a few, and every belt guarded (out of an archer's shot of the open road, or in a tower's reach)
            var (lines, pieces) = BeltLines(sim);
            int feeders = 0;
            var towers = new List<(Vec2 at, float reach)>();
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s) || w.Buildings.items[s].Wrecked) continue;
                var k = T.Buildings[w.Buildings.items[s].Kind];
                if (k.Role == BuildingRole.Extractor || k.Role == BuildingRole.Refiner) feeders++;
                if (k.Role == BuildingRole.Tower) towers.Add((w.Buildings.items[s].Pos, w.TowerReach(w.Buildings.items[s])));
            }
            int maxLines = TrunkLines + towers.Count / TowersPerLine;
            if (lines > maxLines) bad.Add($"trunk: {lines} separate belt lines for {towers.Count} towers, {maxLines} at most");
            if (pieces > PiecesPerFeeder * Math.Max(1, feeders)) bad.Add($"trunk: {pieces} belt pieces for {feeders} camps, mines and makers, {PiecesPerFeeder} each at most");
            int bare = 0; Vec2 firstBare = default;
            for (int s = 0; s < w.BeltPieces.High; s++)
            {
                if (!w.BeltPieces.IsAlive(s)) continue;
                var p = w.BeltPieces.items[s].Pos;
                if (CampSafe(p, open, reach) || towers.Any(t => Vec2.Dist(t.at, p) <= t.reach)) continue;
                if (bare++ == 0) firstBare = p;
            }
            // his grove rule: about 4 trees per camp (its own share, bare trees counted, they grow back), no camp on a grove cut bare
            {
                int ck = T.FindBuilding("lumber_camp");
                float radius = T.Buildings[ck].WorkRadius;
                var camps = Camps(sim); var all = Trees(sim, true); var standing = Trees(sim);
                for (int ci = 0; ci < camps.Count; ci++)
                {
                    var c = camps[ci];
                    var others = camps.Where((o, oi) => oi != ci).ToList();
                    float share = GroveShare(c, all, others, radius);
                    if (share < TreesPerCamp - 0.01f) bad.Add($"grove: lumber_camp at ({c.x:0},{c.y:0}) has {share:0.#} trees of its own, {TreesPerCamp:0.#} at least");
                    else if (!standing.Any(t => Vec2.Dist(t, c) <= radius)) bad.Add($"grove: lumber_camp at ({c.x:0},{c.y:0}) stands on a grove cut bare");
                }
            }
            // his "stone becomes mandatory": from the first night a monster that burns wood comes, at its dusk no wooden wall stands, and
            // every tower that has a stone step has taken it (the arrow tower has none), and half the towers or more shoot stone ammo (an ammo item of level 2 or more: stone arrows)
            int burn = BurnNight(sim);
            if (night >= burn)
            {
                int woodWalls = 0;
                for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s) && T.Walls[w.Walls.items[s].Kind].Material == Materials.Wood) woodWalls++;
                if (woodWalls > 0) bad.Add($"stone: {woodWalls} wooden wall pieces stand on night {night}, and monsters that burn wood come from night {burn}");
                int all = 0, woodCanStone = 0, stoneAmmo = 0;
                for (int s = 0; s < w.Buildings.High; s++)
                {
                    if (!w.Buildings.IsAlive(s) || w.Buildings.items[s].Wrecked || T.Buildings[w.Buildings.items[s].Kind].Role != BuildingRole.Tower) continue;
                    all++;
                    var tiers = T.Buildings[w.Buildings.items[s].Kind].Tiers;
                    if (w.Buildings.items[s].Material == Materials.Wood && tiers != null && tiers.Any(x => x.Material == Materials.Stone)) woodCanStone++;
                    int a = w.Buildings.items[s].Ammo;
                    if (a >= 0 && a < T.ItemLevel.Length && T.ItemLevel[a] >= 2) stoneAmmo++;
                }
                if (woodCanStone > 0) bad.Add($"stone: {woodCanStone} towers that have a stone step are still wood on night {night}");
                if (stoneAmmo * 2 < all) bad.Add($"stone: {stoneAmmo} of {all} towers shoot stone ammo on night {night}");
            }
            bad.AddRange(CheckRepair(sim, night));
            bad.AddRange(CheckSnipe(sim, night, live));
            if (bare > 0) bad.Add($"guarded: {bare} belt pieces in an archer's shot of the road before the walls and in no tower's reach, the first at ({firstBare.x:0},{firstBare.y:0})");
            return bad;
        }


        /// <summary>
        /// His "repair or rebuild during the day ... during the night 10 to 15 times slower. And the bots should know about it" (22 Nov,
        /// card night-repair): as the base meets the night, no building stands wrecked or under HurtShare of its life, and no wall under
        /// HurtShare, when the rules would have taken its repair or rebuild (the pile can pay; a far one counts, the hero could have walked).
        /// </summary>
        public static List<string> CheckRepair(Sim sim, int night)
        {
            var bad = new List<string>();
            var w = sim.World; var T = sim.Content.Tables;
            int left = 0; string first = "";
            // the rules' own yes; refused only as too far (the circle shrinks at night, and the hero can walk by day): the pile pays its price
            bool Could(Command c, Cost price, float scale) { var r = sim.Check(c); return r.Ok || ((r.Reason ?? "").StartsWith("too_far") && w.CanAfford(price, scale)); }
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                ref readonly var b = ref w.Buildings.items[s];
                bool wreck = b.Wrecked, hurt = !wreck && b.MaxHp > 0 && b.Hp < b.MaxHp * HurtShare;
                if (!wreck && !hurt) continue;
                if (!Could(wreck ? new Rebuild(b.Id) : new RepairBuilding(b.Id), w.Worth(b), wreck ? 1f : 1f - b.Hp / b.MaxHp)) continue;
                if (left++ == 0) first = $"{T.Buildings[b.Kind].Name} at ({b.Pos.x:0},{b.Pos.y:0}) {(wreck ? "wrecked" : $"at {b.Hp / b.MaxHp:0%} life")}";
            }
            for (int s = 0; s < w.Walls.High; s++)
            {
                if (!w.Walls.IsAlive(s)) continue;
                ref readonly var wl = ref w.Walls.items[s];
                var wk = T.Walls[wl.Kind];
                if (wl.MaxHp <= 0 || wl.Hp >= wl.MaxHp * HurtShare || wk.RepairItem < 0) continue;
                if (!Could(new RepairWall(wl.Id), new Cost(new[] { wk.RepairItem }, new[] { (int)Math.Ceiling((wl.MaxHp - wl.Hp) / Math.Max(1f, wk.RepairPerItem)) }), 1f)) continue;
                if (left++ == 0) first = $"wall at ({(wl.From.x + wl.To.x) / 2:0},{(wl.From.y + wl.To.y) / 2:0}) at {wl.Hp / wl.MaxHp:0%} life";
            }
            if (left > 0) bad.Add($"repair: {left} things left hurt or wrecked into night {night} though the pile could mend them by day, the first {first}");
            return bad;
        }

        /// <summary>
        /// His "for archer just have more of the arrow turret ahead to snipe them with the focus on archer" (22 Nov, card archer-snipers):
        /// on a night whose wave holds monsters that shoot (the rules' own "ranged" focus), the SnipersAtLeast towers (plus one per
        /// ArchersPerSniper of them, SnipersAtMost in all) stand among the twice as many towers that reach furthest up the road toward the
        /// rifts, as arrow towers set to shoot ranged monsters first (half the front, so a start tower out front keeps its own aim). "Up the road": a tower's front is the longest way still to walk to the fire from a road point it
        /// reaches and sees.
        /// </summary>
        public static List<string> CheckSnipe(Sim sim, int night, ICollection<int>? live)
        {
            var bad = new List<string>();
            var w = sim.World; var T = sim.Content.Tables;
            int archers = WaveOf(sim, night).Where(x => w.FocusMatches(World.FocusRanged, T.Enemies.IndexOf(x.kind))).Sum(x => x.count);
            if (archers == 0) return bad;
            int need = Math.Min(SnipersAtMost, SnipersAtLeast + archers / ArchersPerSniper);
            var towers = new List<(float front, bool sniper, string at)>();
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s) || w.Buildings.items[s].Wrecked) continue;
                ref readonly var b = ref w.Buildings.items[s];
                var k = T.Buildings[b.Kind];
                if (k.Role != BuildingRole.Tower) continue;
                towers.Add((Front(sim, b, live), k.Name == "arrow_tower" && b.FocusFirst == World.FocusRanged, $"{k.Name} at ({b.Pos.x:0},{b.Pos.y:0})"));
            }
            var ahead = towers.Where(t => t.front > 0).OrderByDescending(t => t.front).Take(need * 2).ToList();
            int snipers = ahead.Count(t => t.sniper);
            if (snipers < need)
            {
                bad.Add($"snipe: night {night} sends {archers} archers and {snipers} of the {need * 2} towers furthest up the road are arrow towers shooting archers first, {need} at least; furthest: " + string.Join(", ", ahead.Select(t => $"{t.at} {t.front:0} m out{(t.sniper ? " sniper" : "")}")));
            }
            return bad;
        }

        /// <summary>How far up the road a tower reaches: the longest way still to walk to the fire from a road point it reaches and sees; 0 none.</summary>
        static float Front(Sim sim, in Building b, ICollection<int>? live)
        {
            var w = sim.World;
            float reach = w.TowerReach(b), best = 0;
            foreach (var r in sim.State.EnemyRoad)
            {
                if (live != null && !live.Contains(r.RiftId)) continue;
                float toFire = 0;
                for (int i = r.Points.Count - 1; i >= 0; i--)
                {
                    if (i < r.Points.Count - 1) toFire += Vec2.Dist(r.Points[i], r.Points[i + 1]);
                    var p = r.Points[i];
                    if (toFire > best && Vec2.Dist(p, b.Pos) <= w.ReachAt(b, reach, p) && w.InSightAt(b, p)) best = toFire;
                }
            }
            return best;
        }

        /// <summary>The tower reaches and sees at least one point of the monsters' road (the rules' own reach and sight).</summary>
        public static bool SeesRoad(Sim sim, in Building b, ICollection<int>? live = null)
        {
            var w = sim.World;
            float reach = w.TowerReach(b);
            foreach (var r in sim.State.EnemyRoad)
            {
                if (live != null && !live.Contains(r.RiftId)) continue;
                foreach (var p in r.Points)
                    if (Vec2.Dist(p, b.Pos) <= w.ReachAt(b, reach, p) && w.InSightAt(b, p)) return true;
            }
            return false;
        }

        /// <summary>
        /// 21 Nov (night6-jump: the abbey's rift a sends nobody on any night, yet the bot stood a volley tower and three walls on its road):
        /// the ids of the rifts that send at least one monster, night or day, by the map's waves. Null when the map has no waves block.
        /// </summary>
        public static HashSet<int>? LiveRifts(Sim sim, string mapFile)
        {
            var j = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText(mapFile));
            if (j["waves"]?["nights"] is not Newtonsoft.Json.Linq.JArray nights) return null;
            var names = new HashSet<string>();
            foreach (var n in nights)
                foreach (var block in new[] { n["byRift"], n["day"]?["byRift"] })
                    if (block is Newtonsoft.Json.Linq.JObject br)
                        foreach (var kv in br)
                            if (kv.Value is Newtonsoft.Json.Linq.JArray rows && rows.Any(r => ((int?)r["count"] ?? 0) > 0)) names.Add(kv.Key);
            foreach (var n in nights)
                if (n["bosses"] is Newtonsoft.Json.Linq.JArray bosses)
                    foreach (var b in bosses) if ((string?)b["rift"] is string rn) names.Add(rn);
            var ids = new HashSet<int>();
            foreach (var r in sim.State.Rifts) if (names.Contains(r.Name)) ids.Add(r.Id);
            return ids.Count > 0 ? ids : null;
        }

        public static List<string> Check(Sim sim, int pileAdded, int pileSpent, ICollection<int>? live = null, int night = 0)
        {
            var bad = new List<string>();
            var st = sim.State; var w = sim.World; var t = sim.Content.Tables;
            var fire = st.Hearthfire.Pos;
            var road = new List<Vec2>();
            foreach (var r in st.EnemyRoad) road.AddRange(r.Points);
            for (int s = 0; s < w.Buildings.High; s++)
            {
                if (!w.Buildings.IsAlive(s)) continue;
                ref readonly var b = ref w.Buildings.items[s];
                if (b.Wrecked || b.Id == st.Hearthfire.Id) continue;
                var k = t.Buildings[b.Kind];
                if (k.Name.StartsWith("belt")) continue;
                string at = $"{k.Name} at ({b.Pos.x:0},{b.Pos.y:0})";
                float d = Vec2.Dist(b.Pos, fire);
                if (d > (k.Role == BuildingRole.Extractor ? 45 : 30)) bad.Add($"near: {at} is {d:0} m from the fire");
                w.LightOfId(b.Id, out var why);
                if (k.Role == BuildingRole.Tower)
                {
                    if (why == LightReason.EmptyShots || why == LightReason.NoBelt) bad.Add($"fed: {at} has no shots ({why})");
                    if (!SeesRoad(sim, b, live)) bad.Add($"faces: {at} reaches no road point it can see");
                }
                // Full with a way out is fine (the tower it feeds is full); full with no way out, or no belt at all, is a belt to nowhere.
                else if ((k.Role == BuildingRole.Extractor || k.Role == BuildingRole.Refiner) && ((why == LightReason.OutputFull && b.OutWayCount == 0) || why == LightReason.NoBelt))
                    bad.Add($"belts: {at} has nowhere to send its goods ({why})");
            }
            int held = 0;
            foreach (var item in new[] { "wood", "plank" }) { int i = st.ItemIndex(item); if (i >= 0) held += st.PileByItem[i]; }
            if (held >= 150 && pileSpent * 2 < pileAdded) bad.Add($"spends: spent {pileSpent} of {pileAdded} that came in since dawn, holds {held} wood and planks");
            if (night > 0) bad.AddRange(CheckHard(sim, night, live));
            return bad;
        }

        /// <summary>One line per rule: how many dusks it held of how many, and its first break.</summary>
        public static IEnumerable<string> Summary(IEnumerable<Tournament.GameResult> games)
        {
            var dusks = games.SelectMany(g => g.Nights.Where(n => n.Sense != null).Select(n => (g.Seed, n.Night, n.Sense!))).ToList();
            foreach (var rule in Names)
            {
                var broke = dusks.Where(x => x.Item3.Any(l => l.StartsWith(rule + ":"))).ToList();
                string first = broke.Count == 0 ? "" : $"; first: seed {broke[0].Seed} dusk {broke[0].Night}, " + string.Join("; ", broke[0].Item3.Where(l => l.StartsWith(rule + ":")).Take(3).Select(l => l.Substring(rule.Length + 2)))
                                                       + (broke[0].Item3.Count(l => l.StartsWith(rule + ":")) > 3 ? $" (and {broke[0].Item3.Count(l => l.StartsWith(rule + ":")) - 3} more)" : "");
                yield return $"{(broke.Count == 0 ? "ok  " : "FAIL")} {rule,-6} held at {dusks.Count - broke.Count} of {dusks.Count} dusks{first}";
            }
        }
    }
}
