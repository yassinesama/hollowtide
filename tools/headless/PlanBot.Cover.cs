#nullable enable
using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 23 Nov, his "it should have an idea of the gap and know how many turret supplied are missing" and "the math should adapt to the wave
    /// and turret dmg": the coverage arithmetic, from the rows only. Per group of a night's wave (its row: kind, count, when it comes), the
    /// damage a second it needs: its life over the time it gives (until the next group comes, at least the night's shortest length).
    /// Against it, what the standing fed towers deal to it a second (their wood feed's damage and rate, the "vs" for its class, a splash
    /// counted on the crowd that fits in it). The hardest group sets the gap; per buildable tower kind, how many more fed ones close it. The
    /// hero's share apart, bow and sword (the sword counting the crowd in its arc).
    /// </summary>
    public sealed partial class PlanBot
    {
        /// <summary>
        /// The kinds of damage a group calls for, read from the rows (his "use dmg as a proxy instead of tower itself"): "air" for a group that
        /// flies (only a tower whose row hits the air reaches it), "blast" for a crowd a splash in the rows takes three or more of at once, else
        /// "single" (one target at a time).
        /// </summary>
        public static readonly string[] DamageKinds = { "single", "blast", "air" };
        public static string KindOfGroup(Tables T, EnemyKind e, int count)
        {
            if (e.Flies) return "air";
            float best = 1;
            for (int k = 0; k < T.Buildings.Count; k++)
            {
                var b = T.Buildings[k];
                if (b.Retired || b.FeedByItem == null) continue;
                foreach (var f in b.FeedByItem) if (f != null && f.Splash > 0) best = Math.Max(best, CrowdHits(f.Splash, e.Radius, count));
            }
            return best >= 3 ? "blast" : "single";
        }

        public sealed class Coverage
        {
            public float Need, Have, Gap, HeroBow, HeroSword, GapWithHero;
            /// <summary>Per kind of damage: what the hardest group of that kind needs a second, what the fed towers deal it, the gap.</summary>
            public readonly Dictionary<string, (float need, float have, float gap)> ByKind = new Dictionary<string, (float, float, float)>();
            /// <summary>Per kind of damage: the hardest group of that kind (monster kind, count), for the script that closes its gap.</summary>
            public readonly Dictionary<string, (int enemy, int count)> Group = new Dictionary<string, (int, int)>();
            /// <summary>The kinds of damage whose hardest group walks under a dome: only towers that go through one close it.</summary>
            public readonly HashSet<string> Under = new HashSet<string>();
            /// <summary>Per kind of damage whose hardest group is under a dome: its holder's kind, the share of the time that is open now, and what the towers that do not go through would deal it open.</summary>
            public readonly Dictionary<string, (int holder, float open, float raw)> Domes = new Dictionary<string, (int, float, float)>();
            public readonly Dictionary<string, int> Missing = new Dictionary<string, int>();
            public readonly Dictionary<string, (float wood, float plank)> Cost = new Dictionary<string, (float, float)>();
        }

        /// <summary>The night's shortest length counted on (his "taking only into account the day which are predictable ... at least 30 sec").</summary>
        public const float NightFloor = 30;

        static float VsOf(Tables T, BuildingKind k, ShotKind f, int cls)
        {
            if (cls < 0) return 1;
            if (f.Vs != null && cls < f.Vs.Length && f.Vs[cls] > 0) return f.Vs[cls];
            if (k is GameBuildingKind gk && gk.Vs != null && cls < gk.Vs.Length && gk.Vs[cls] > 0) return gk.Vs[cls];
            return 1;
        }

        /// <summary>Monsters of a crowd one splash covers: its area over the room each takes (two radii across), at most the group.</summary>
        static float CrowdHits(float splash, float radius, int count)
        {
            if (splash <= 0) return 1;
            float each = (float)Math.PI * (2 * Math.Max(0.2f, radius)) * (2 * Math.Max(0.2f, radius));
            return Math.Max(1, Math.Min(count, (float)Math.PI * splash * splash / each));
        }

        /// <summary>This kind holds up a dome (its row): shots stop at it, its own shield too, unless the tower's row pierces domes or its shot cracks them.</summary>
        static bool Holds(EnemyKind e) => e is GameEnemyKind g && g.DomeRadius > 0;
        static bool Through(BuildingKind k, ShotKind? f) => k is GameBuildingKind g && g.PiercesDome || f is GameShotKind s && s.CracksDome;
        /// <summary>Shots go through a dome whole: the row's word (a piercer). One that cracks it opens it for the rest for a time: CracksPerSecond.</summary>
        static bool Pierces(BuildingKind k) => k is GameBuildingKind g && g.PiercesDome;
        static float CracksPerSecond(ShotKind? f) => f is GameShotKind s && s.CracksDome ? f.ShotsPerSecond : 0;
        /// <summary>The share of the time this holder's dome is open under so many cracking shots a second (its row's crack seconds each, at most the whole time).</summary>
        static float OpenShare(EnemyKind holder, float cracks) => holder is GameEnemyKind g ? Math.Min(1, cracks * g.DomeCrackSeconds) : 0;
        /// <summary>The same for a tower on its counted feed.</summary>
        static bool Through(Tables T, BuildingKind k) => Through(k, CountedFeed(T, k));

        /// <summary>
        /// Rows under a dome apart: of what follows a dome holder (the row's word) as many as the holders' domes shelter (their number times the capacity
        /// of the row). Only a tower that goes through a dome deals to them.
        /// </summary>
        static (List<WaveEntry> rows, HashSet<WaveEntry> under) UnderDomes(Tables T, List<WaveEntry> rows)
        {
            var under = new HashSet<WaveEntry>(); var all = new List<WaveEntry>();
            var room = new Dictionary<int, int>();
            foreach (var r in rows) if (r.Enemy >= 0 && Holds(T.Enemies[r.Enemy])) room[r.Enemy] = room.GetValueOrDefault(r.Enemy) + r.Count * Math.Max(1, r.Groups) * ((GameEnemyKind)T.Enemies[r.Enemy]).DomeCapacity;
            foreach (var r in rows.OrderBy(r => r.DelaySeconds))
            {
                int n = r.Count * Math.Max(1, r.Groups);
                if (r.Follows < 0 || r.LeavesAfter || T.Enemies[r.Enemy].Flies || !room.TryGetValue(r.Follows, out int left) || left <= 0) { all.Add(r); continue; }
                int covered = Math.Min(n, left); room[r.Follows] = left - covered;
                var inside = new WaveEntry { Enemy = r.Enemy, Count = covered, Groups = 1, DelaySeconds = r.DelaySeconds, Follows = r.Follows };
                under.Add(inside); all.Add(inside);
                if (n > covered) all.Add(new WaveEntry { Enemy = r.Enemy, Count = n - covered, Groups = 1, DelaySeconds = r.DelaySeconds, Follows = r.Follows });
            }
            return (all, under);
        }

        /// <summary>A tower kind's damage a second on a group of this monster kind, on this feed, else its wood feed (else its first).</summary>
        public static float TowerDps(Tables T, BuildingKind k, EnemyKind e, int count, int item = -1, bool noDome = false)
        {
            if (k.FeedByItem == null) return 0;
            int wood = T.Items.Find("wood");
            var f = item >= 0 ? k.FeedByItem[item] : wood >= 0 && wood < k.FeedByItem.Length && k.FeedByItem[wood] != null ? k.FeedByItem[wood] : k.FeedByItem.FirstOrDefault(x => x != null);
            if (f == null) return 0;
            if (e.Flies && !k.HitsAir) return 0;
            if (!e.Flies && !k.HitsGround) return 0;
            if (!noDome && Holds(e) && !Through(k, f)) return 0;
            int cls = (e as GameEnemyKind)?.Class ?? -1;
            return f.Damage * f.ShotsPerSecond * VsOf(T, k, f, cls) * CrowdHits(f.Splash, e.Radius, count);
        }

        /// <summary>The arithmetic for one night. rows: its wave; towers: the kinds standing and fed (each counted whole); kinds: the tower kinds the bot may build.</summary>
        public static Coverage Cover(Tables T, HeroConfig hero, List<WaveEntry> rows, List<int> towers, List<int> kinds, float floor = NightFloor, Func<EnemyKind, float>? walk = null, Dictionary<WaveEntry, (float seconds, float scale)>? slow = null) =>
            Cover(T, hero, rows, (e, n) => towers.Select(t => TowerDps(T, T.Buildings[t], e, n, -1, true)).ToArray(), kinds, floor, walk, slow, towers.Select(t => Pierces(T.Buildings[t])).ToArray(), towers.Select(t => CracksPerSecond(CountedFeed(T, T.Buildings[t]))).ToArray());

        /// <summary>
        /// The same, with what each tower deals a second to a group (its monster kind, its count) worked out by the caller. The need is the largest
        /// over windows of the wave: from one group's time to a later one's (the last: the floor after it), at least the floor, the life of the
        /// groups that come in it over its length (23 Nov, night 4: 32 runners, 6 archers and 6 exploders inside 30 s, each was judged alone). In a
        /// window each tower's time is spent once: on the group it deals the most to, then on the next; alike, the air first, then the single ones, then
        /// the crowd.
        /// </summary>
        static Coverage Cover(Tables T, HeroConfig hero, List<WaveEntry> rows, Func<EnemyKind, int, float[]> deals, List<int> kinds, float floor = NightFloor, Func<EnemyKind, float>? walk = null, Dictionary<WaveEntry, (float seconds, float scale)>? slow = null, bool[]? through = null, float[]? cracks = null)
        {
            var c = new Coverage();
            HashSet<WaveEntry> under; (rows, under) = UnderDomes(T, rows);
            var groups = rows.Where(r => r.Enemy >= 0 && r.Count > 0).OrderBy(r => r.DelaySeconds).ToList();
            if (groups.Count == 0) { foreach (int k in kinds) c.Missing[T.Buildings[k].Name] = 0; return c; }
            foreach (var dk in DamageKinds) c.ByKind[dk] = (0, 0, 0);
            int N(WaveEntry g) => g.Count * Math.Max(1, g.Groups);
            // a boss and what it spawns come for longer than a window (slow: the seconds, and the boss's life scale): asked at that rate for all of it
            float Long(int i) => slow != null && slow.TryGetValue(groups[i], out var x) ? x.seconds : 0;
            float Life(int i) => N(groups[i]) * T.Enemies[groups[i].Enemy].Hp * (slow != null && slow.TryGetValue(groups[i], out var x) ? x.scale : 1);
            var kindOf = groups.Select(g => KindOfGroup(T, T.Enemies[g.Enemy], N(g))).ToList();
            var rate = groups.Select(g => (float[])deals(T.Enemies[g.Enemy], N(g)).Clone()).ToList();
            int towers = rate[0].Length;
            // a group in a dome: a tower that goes through deals it all; the rest, the share of the time the dome is open under the rocks that crack it
            var dome = groups.Select(g => under.Contains(g) ? g.Follows : Holds(T.Enemies[g.Enemy]) ? g.Enemy : -1).ToList();
            float crack = cracks == null ? 0 : cracks.Sum();
            var raw = rate.Select(r => (float[])r.Clone()).ToList(); var open = dome.Select(h => h < 0 ? 1f : OpenShare(T.Enemies[h], crack)).ToList();
            bool Goes(int t) => through != null && t < through.Length && through[t];
            for (int i = 0; i < groups.Count; i++) if (dome[i] >= 0) for (int t = 0; t < towers; t++) if (!Goes(t)) rate[i][t] *= open[i];
            var ends = groups.Select(g => g.DelaySeconds).Append(groups[^1].DelaySeconds + floor).Distinct().ToList();
            WaveEntry hardest = groups[0]; float worst = float.MinValue; var kindWorst = new Dictionary<string, float>();
            // a kind that blows itself up on a wall has to fall on its way: its own window, its life over the seconds it walks in the towers' reach
            // (walk), beside what else came in the window before it and is still asked (the abbey's night 4: 6 exploders open the wall)
            bool Blows(int i) => T.Enemies[groups[i].Enemy].BlastRadius > 0 && T.Enemies[groups[i].Enemy].BlastWallDamage > 0;
            var windows = groups.Select(g => g.DelaySeconds).Distinct().SelectMany(start => ends.Select(x => x - start).Where(x => x > floor).Append(floor).Select(length => (start, length, blower: -1)))
                .Concat(walk == null ? Enumerable.Empty<(float start, float length, int blower)>() : Enumerable.Range(0, groups.Count).Where(Blows).Select(i => (start: groups[i].DelaySeconds, length: floor, blower: i))).ToList();
            foreach (var (start, length, blower) in windows)
                {
                    var inside = Enumerable.Range(0, groups.Count).Where(i => groups[i].DelaySeconds <= start && start < groups[i].DelaySeconds + Long(i) || (blower >= 0 ? groups[i].DelaySeconds <= start && groups[i].DelaySeconds > start - length : groups[i].DelaySeconds >= start && groups[i].DelaySeconds < start + length)).ToList();
                    var need = inside.ToDictionary(i => i, i => Life(i) / (i == blower ? Math.Clamp(walk!(T.Enemies[groups[i].Enemy]), 1, length) : Math.Max(length, Long(i))));
                    var have = inside.ToDictionary(i => i, _ => 0f);
                    var left = Enumerable.Repeat(1f, towers).ToArray();
                    // each tower to the group it deals the most to, then to the next; what it deals alike goes to the air first, then the single ones, then the crowd
                    var top = Enumerable.Range(0, towers).Select(t => inside.Max(i => rate[i][t])).ToArray();
                    foreach (var (i, t) in inside.SelectMany(i => Enumerable.Range(0, towers).Where(t => rate[i][t] > 0).Select(t => (i, t)))
                        .OrderByDescending(x => Math.Round(rate[x.i][x.t] / top[x.t], 3)).ThenBy(x => kindOf[x.i] == "air" ? 0 : kindOf[x.i] == "single" ? 1 : 2).ThenBy(x => x.i).ThenBy(x => x.t))
                    {
                        float part = Math.Min(left[t], (need[i] - have[i]) / rate[i][t]);
                        if (part <= 0) continue;
                        have[i] += part * rate[i][t]; left[t] -= part;
                    }
                    // what is left over shows as a surplus on the window's largest group it can hit
                    for (int t = 0; t < towers; t++)
                        if (left[t] > 0.001f && inside.Where(i => rate[i][t] > 0).OrderByDescending(i => need[i]).Select(i => (int?)i).FirstOrDefault() is int most) { have[most] += left[t] * rate[most][t]; left[t] = 0; }
                    float gap = inside.Sum(i => Math.Max(0, need[i] - have[i])), all = need.Values.Sum(), dealt = have.Values.Sum();
                    float by = gap > 0 ? gap : all - dealt;
                    int hard = inside.OrderByDescending(i => need[i] - have[i]).First();
                    if (by > worst) { worst = by; c.Need = all; c.Have = gap > 0 ? all - gap : dealt; c.Gap = gap; hardest = groups[hard]; }
                    foreach (var part in inside.GroupBy(i => kindOf[i]))
                    {
                        float n = part.Sum(i => need[i]), h = part.Sum(i => have[i]), g = part.Sum(i => Math.Max(0, need[i] - have[i])), w = g > 0 ? g : n - h;
                        if (kindWorst.TryGetValue(part.Key, out float before) && w <= before) continue;
                        int hardOf = part.OrderByDescending(i => need[i] - have[i]).First();
                        kindWorst[part.Key] = w; c.ByKind[part.Key] = (n, g > 0 ? n - g : h, g); c.Group[part.Key] = (groups[hardOf].Enemy, N(groups[hardOf]));
                        if (under.Contains(groups[hardOf]) || dome[hardOf] >= 0) { c.Under.Add(part.Key); c.Domes[part.Key] = (dome[hardOf], open[hardOf], Enumerable.Range(0, towers).Where(t => !Goes(t)).Sum(t => raw[hardOf][t])); } else { c.Under.Remove(part.Key); c.Domes.Remove(part.Key); }
                    }
                }
            var he = T.Enemies[hardest.Enemy]; int hn = hardest.Count * Math.Max(1, hardest.Groups);
            c.HeroBow = hero.BowDamage * hero.BowShotsPerSecond;
            // the sword's arc holds the crowd that fits in it: the arc's area over the room each monster takes
            float arcArea = (float)Math.PI * hero.SwordRange * hero.SwordRange * Math.Clamp(hero.SwordArcDegrees / 360f, 0.05f, 1f);
            float room = (float)Math.PI * (2 * Math.Max(0.2f, he.Radius)) * (2 * Math.Max(0.2f, he.Radius));
            c.HeroSword = he.Flies ? 0 : hero.SwordDamage * hero.SwordHitsPerSecond * Math.Max(1, Math.Min(hn, arcArea / room));
            c.GapWithHero = Math.Max(0, c.Gap - Math.Max(c.HeroBow, c.HeroSword));
            int woodItem = T.Items.Find("wood"), plankItem = T.Items.Find("plank");
            foreach (int k in kinds)
            {
                var bk = T.Buildings[k]; float dps = TowerDps(T, bk, he, hn);
                // a gap under an eighth of the need is covered: the arithmetic is not finer than that (2 volleys on night 2 leave 5 of 50)
                int miss = dps <= 0 ? 99 : c.Gap <= 0.125f * c.Need ? 0 : (int)Math.Ceiling(c.Gap / dps);
                c.Missing[bk.Name] = miss;
                c.Cost[bk.Name] = (miss >= 99 ? 0 : miss * bk.Cost.Count(woodItem), miss >= 99 ? 0 : miss * (plankItem >= 0 ? bk.Cost.Count(plankItem) : 0));
            }
            return c;
        }

        /// <summary>
        /// A night's wave rows as the map writes them, each group with its own count and delay (the game's ComingWave sums them by kind, which
        /// loses when each group comes: 70 runners at once instead of 20, 25, 25 thirty seconds apart). Read through the game's own NightOf.
        /// </summary>
        public static List<WaveEntry> WaveRows(Sim sim, int night)
        {
            var m = typeof(Sim).GetMethod("NightOf", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance);
            var nw = m?.Invoke(sim, new object[] { night });
            var by = nw?.GetType().GetField("ByRift")?.GetValue(nw) as List<(string rift, WaveEntry row)>;
            if (by != null && by.Count > 0) return by.Select(x => x.row).Where(r => r.Enemy >= 0 && r.Count > 0).ToList();
            return sim.ComingWave(night, out _).ToList();
        }

        /// <summary>
        /// A night's bosses as rows of its wave, every one the game sends (they leave the rift with the first group: a slow one comes later, by its
        /// walk), with the seconds it can be shot (its walk in the towers' reach and the time a wall holds it), its life scale, and what its row spawns
        /// on the way and at its death.
        /// </summary>
        public static Dictionary<WaveEntry, (float seconds, float scale)> BossRows(Sim sim, int night, Func<EnemyKind, float> walk)
        {
            var T = sim.Content.Tables; var slow = new Dictionary<WaveEntry, (float, float)>();
            var list = new List<(int enemy, string rift, float hpScale)>(); sim.BossesOf(night, list);
            sim.ComingWave(night, out int first);
            if (first >= 0 && !list.Any(b => b.enemy == first)) list.Add((first, "", 1));
            if (list.Count == 0) return slow;
            var fire = sim.State.Hearthfire.Pos;
            var roads = sim.State.EnemyRoad.Where(r => r.Points.Count >= 2).Select(r => Enumerable.Range(1, r.Points.Count - 1).Sum(i => Vec2.Dist(r.Points[i - 1], r.Points[i]))).ToList();
            float road = Math.Max(10, (roads.Count == 0 ? 80 : roads.Average()) - 20);   // to the last 20 m before the fire, where the towers stand
            var rows = WaveRows(sim, night).Where(r => !T.Enemies[r.Enemy].Flies).ToList();
            float crowd = rows.Count == 0 ? 4 : Math.Max(0.2f, T.Enemies[rows.OrderByDescending(r => r.Count * Math.Max(1, r.Groups)).First().Enemy].Speed);
            foreach (var (enemy, _, scale) in list)
            {
                var e = T.Enemies[enemy]; float speed = Math.Max(0.2f, e.Speed), delay = Math.Max(0, road / speed - road / crowd), seconds = NightFloor + walk(e);
                slow[new WaveEntry { Enemy = enemy, Count = 1, Groups = 1, DelaySeconds = delay }] = (seconds, scale);
                if (e.SpawnsKind >= 0 && e.SpawnEverySeconds > 0 && (int)((road / speed + NightFloor) / e.SpawnEverySeconds) * e.SpawnsCount is int born && born > 0)
                    slow[new WaveEntry { Enemy = e.SpawnsKind, Count = born, Groups = 1, DelaySeconds = 0 }] = (road / speed + NightFloor, 1);
                if (e.OnDeathKind >= 0 && e.OnDeathCount > 0) slow[new WaveEntry { Enemy = e.OnDeathKind, Count = e.OnDeathCount, Groups = 1, DelaySeconds = delay + seconds }] = (0, 1);
            }
            return slow;
        }

        /// <summary>
        /// The script's pick to close one kind of damage's gap: among the tower kinds the stage allows, the most damage a second on that
        /// kind's hardest group per wood of price (planks counted twice), and how many of it (none when covered). His "it switch automatically
        /// towers": a new unlock with more damage per wood takes over by itself.
        /// </summary>
        public static (int kind, int count) BestFor(Tables T, Coverage c, string dk, List<int> kinds)
        {
            var ranked = ClosersOf(T, c, dk, kinds);
            return ranked.Count == 0 ? (-1, 0) : (ranked[0].kind, (int)Math.Ceiling(c.ByKind[dk].gap / ranked[0].dps));
        }

        /// <summary>Every tower kind that deals damage to that gap's group, the most damage a second per wood first (empty when covered).</summary>
        static List<(int kind, float dps)> ClosersOf(Tables T, Coverage c, string dk, List<int> kinds, float margin = Eighth)
        {
            var list = new List<(int kind, float dps, float per)>();
            if (c.ByKind.TryGetValue(dk, out var v) && Open(v, margin) && c.Group.TryGetValue(dk, out var g))
            {
                var e = T.Enemies[g.enemy]; int woodItem = T.Items.Find("wood"), plankItem = T.Items.Find("plank");
                foreach (int k in kinds)
                {
                    var bk = T.Buildings[k]; var feed = CountedFeed(T, bk); float own = TowerDps(T, bk, e, g.count, -1, true), dps = own;
                    // under a dome: a piercer deals its own; a cracker opens it for what stands too; any other only what is open
                    if (c.Under.Contains(dk) && c.Domes.TryGetValue(dk, out var d) && !Pierces(bk))
                    {
                        float after = Math.Min(1, d.open + OpenShare(T.Enemies[d.holder], CracksPerSecond(feed)));
                        dps = own * after + d.raw * (after - d.open);
                    }
                    // the wood, and every other item of the price at the planks' weight
                    float price = Math.Max(1, bk.Cost.Count(woodItem) + 2 * bk.Cost.Items.Where(i => i != woodItem).Distinct().Sum(i => bk.Cost.Count(i)));
                    if (dps > 0) list.Add((k, dps, dps / price));
                }
            }
            return list.OrderByDescending(x => x.per).Select(x => (x.kind, x.dps)).ToList();
        }
        /// <summary>A gap over an eighth of the need (the arithmetic is not finer than that).</summary>
        static bool Open((float need, float have, float gap) v, float margin = Eighth) => v.gap > Math.Max(0.01f, margin * v.need);
        const float Eighth = 0.125f;
        /// <summary>The kind of damage with the largest open gap of a night, null when all is covered.</summary>
        static string? WidestGap(Coverage c, float margin = Eighth) => c.ByKind.Where(x => Open(x.Value, margin)).OrderByDescending(x => x.Value.gap).Select(x => x.Key).FirstOrDefault();
        /// <summary>The items the prices of the tower kinds ask, in the items' order (read from the rows: the names of the lacks facts).</summary>
        static List<int> TowerPriceItems(Tables T) => AllTowerKinds(T).SelectMany(k => T.Buildings[k].Cost.Items).Distinct().OrderBy(i => i).ToList();
        /// <summary>What the pile lacks of an item to pay so many of a kind.</summary>
        float LacksOf(int kind, int count, int item)
        {
            int at = St.ItemIndex(T.Items[item]);
            return Math.Max(0, count * T.Buildings[kind].Cost.Count(item) - (at >= 0 ? St.PileByItem[at] : 0));
        }

        /// <summary>The tower kinds this bot may build (its stage), in the rows' order.</summary>
        List<int> TowerKinds() => Enumerable.Range(0, T.Buildings.Count).Where(k => T.Buildings[k].Role == BuildingRole.Tower && !T.Buildings[k].Retired && !Barred(T.Buildings[k].Name)).ToList();
        static List<int> AllTowerKinds(Tables T) => Enumerable.Range(0, T.Buildings.Count).Where(k => T.Buildings[k].Role == BuildingRole.Tower && !T.Buildings[k].Retired && (T.Buildings[k] as GameBuildingKind)?.ContentKind != null).ToList();

        /// <summary>One way the monsters come by: its points a metre apart up to the first wall that holds them, then the last 3 m before that wall.</summary>
        sealed class Way { public readonly List<Vec2> Walk = new List<Vec2>(), Hold = new List<Vec2>(); public Vec2 Rift; }
        List<Way> ways = new List<Way>(); long waysAt = -1;
        /// <summary>
        /// The ways of tonight's live rifts, from the rules' own traced roads. Past the first wall nothing is counted: a tower that only reaches the
        /// road behind a standing wall has nothing to shoot (23 Nov: 9 to 11 towers stood there, one fired, and all were counted as cover).
        /// </summary>
        List<Way> Ways()
        {
            if (waysAt >= 0 && sim.TickCount - waysAt < 2 * SimTime.TicksPerSecond) return ways;
            ways = new List<Way>(); waysAt = sim.TickCount;
            var mids = SenseRules.WallsStanding(sim).Select(x => (x.Item1 + x.Item2) * 0.5f).ToList();
            for (int ri = 0; ri < St.EnemyRoad.Count; ri++)
            {
                var r = St.EnemyRoad[ri];
                if (r.Points.Count < 2 || Live != null && !Live.Contains(r.RiftId) || sim.Dormant(ri)) continue;
                var way = new Way { Rift = r.Points[0] };
                foreach (var q in SenseRules.OpenRoad(sim, Enumerable.Empty<(Vec2, Vec2)>(), new[] { r.RiftId }))
                {
                    way.Walk.Add(q);
                    if (!mids.Any(m => Vec2.DistSq(m, q) < 2.25f)) continue;
                    way.Hold.AddRange(way.Walk.Skip(Math.Max(0, way.Walk.Count - 4)));
                    break;
                }
                if (way.Walk.Count > 0) ways.Add(way);
            }
            return ways;
        }

        /// <summary>
        /// The share of the time a group gives (the seconds its need is counted over) that a tower can shoot it: its walk through the tower's reach
        /// and sight (the rules' own) at its speed, and the whole time it is held where the tower reaches the hold. A flyer: the straight line from
        /// the rift to the fire. The mean over the ways, at most 1.
        /// </summary>
        float ShotShare(in Building b, EnemyKind e, float time) => time <= 0 ? 0 : ShotTime(b, e, time).capped / time;

        /// <summary>The seconds of ShotShare, uncapped for ranking spots (more of the way in reach is better), and whether a hold is in reach.</summary>
        (float seconds, bool held) ShotSeconds(in Building b, EnemyKind e, float time) { var x = ShotTime(b, e, time); return (x.seconds, x.held); }
        (float seconds, float capped, bool held) ShotTime(in Building b, EnemyKind e, float time)
        {
            var all = Ways(); if (all.Count == 0 || time <= 0) return (0, 0, false);
            bool anyHeld = false; float capped = 0;
            var w = sim.World; float reach = w.TowerReach(b), sum = 0, speed = Math.Max(0.2f, e.Speed); var fire = St.Hearthfire.Pos;
            foreach (var way in all)
            {
                float seconds = 0;
                if (e.Flies)
                {
                    int n = Math.Max(1, (int)Vec2.Dist(way.Rift, fire));
                    for (int i = 0; i <= n; i++) if (Vec2.Dist(way.Rift + (fire - way.Rift) * (i / (float)n), b.Pos) <= reach) seconds += 1 / speed;
                    if (Vec2.Dist(fire, b.Pos) <= reach) seconds = time;   // it stays at the fire it attacks
                }
                else
                {
                    foreach (var q in way.Walk) if (Vec2.Dist(q, b.Pos) <= w.ReachAt(b, reach, q) && w.InSightAt(b, q)) seconds += 1 / speed;
                    int held = 0;
                    foreach (var q in way.Hold) if (Vec2.Dist(q, b.Pos) <= w.ReachAt(b, reach, q) && w.InSightAt(b, q)) held++;
                    if (held > 0) { seconds += time * held / way.Hold.Count; anyHeld = true; }
                    // no wall on the way: what reaches the fire stays there
                    if (way.Hold.Count == 0 && Vec2.Dist(fire, b.Pos) <= reach) seconds = time;
                }
                sum += seconds; capped += Math.Min(time, seconds);
            }
            return (sum / all.Count, capped / all.Count, anyHeld);
        }

        /// <summary>The standing towers' worth against a group, in towers shooting it the whole time (the facts multiply it by their damage).</summary>
        public float TowersWorth(EnemyKind e, float time) => Shooting(time).Sum(x => x.able * ShotShare(x.b, e, time));

        /// <summary>
        /// The towers that can shoot over so many seconds: the shots each holds plus what its line brings it, in shares of those seconds' shots. A line
        /// brings the items its makers give that the tower's row takes (a sawmill's belt of planks brings 0), shared by the towers on it; an empty
        /// tower gets nothing whatever the line says. ordered: towers rising, ordered, or up under a minute count by their line, for what is ordered next.
        /// </summary>
        List<(Building b, float able)> Shooting(float time, bool any = false, bool ordered = false)
        {
            var list = new List<(Building, float)>();
            List<SupplyLine>? lines = null;   // asked only for a tower whose own shots do not last (the facts ask this every tick)
            for (int s = 0; s < St.Buildings.High; s++)
            {
                if (!St.Buildings.IsAlive(s)) continue;
                var b = St.Buildings.Items[s];
                if (b.Wrecked || b.Rising && !ordered || !St.IsTower(b)) continue;
                sim.World.LightOfId(b.Id, out var why);
                bool fresh = ordered && (b.Rising || !stood.TryGetValue(b.Id, out var up) || up.day == St.Clock.Day && St.Clock.Tick / SimTime.TicksPerSecond - up.second < 60);
                var k = T.Buildings[b.Kind]; float able = 1;
                if (k.FeedByItem != null && b.Shots != null)
                {
                    float held = 0;
                    for (int i = 0; i < k.FeedByItem.Length && i < b.Shots.Length; i++)
                        if (k.FeedByItem[i] is ShotKind f) held += (b.Shots[i] + (b.Stock != null && i < b.Stock.Length ? b.Stock[i] * f.ShotsPerItem : 0)) / Math.Max(0.01f, f.ShotsPerSecond * time);
                    var line = why == LightReason.EmptyShots && !fresh || held >= 1 || any && held > 0 ? null : (lines ??= LinesOf(sim)).FirstOrDefault(l => l.Towers.Contains(b.Id));
                    able = Math.Min(1, held + (line == null ? 0 : Usable(line, k) / Math.Max(UsesPerMinute(T, k), line.Used)));
                }
                if (able > 0) list.Add((b, able));
            }
            // ordered and the hero on his way to it: no building yet
            if (ordered) foreach (var x in extras) if (!ids.ContainsKey(x.key) && T.FindBuilding(x.kind) is int kind && kind >= 0 && T.Buildings[kind].Role == BuildingRole.Tower) list.Add((new Building { Kind = kind, Pos = x.at }, 1));
            return list;
        }

        /// <summary>Items a minute a line's makers give that this tower kind takes (its Given counts every item; a maker it reads as giving nothing counts in the same share).</summary>
        float Usable(SupplyLine line, BuildingKind tower)
        {
            if (tower.FeedByItem == null) return 0;
            bool Takes(int item) => item >= 0 && item < tower.FeedByItem.Length && tower.FeedByItem[item] != null;
            float all = 0, good = 0;
            foreach (int m in line.Makers)
            {
                if (!St.Buildings.TryResolve(m, out int s)) continue;
                var b = St.Buildings.Items[s]; var k = T.Buildings[b.Kind]; float row = GivesPerMinute(k);
                all += row;
                if (k.Role == BuildingRole.Refiner) { if (k.Recipes.Any(r => r.Out.Any(Takes))) good += row; continue; }
                int item = b.NodeSlot >= 0 && b.NodeSlot < sim.World.Nodes.High && sim.World.Nodes.IsAlive(b.NodeSlot) ? sim.World.Nodes.Items[b.NodeSlot].Item : ItemOfExtractor(k);
                if (Takes(item)) good += row;
            }
            return all <= 0 ? 0 : line.Given * good / all;
        }
        /// <summary>What a line still has for one more tower of this kind, a minute.</summary>
        float SpareFor(SupplyLine line, BuildingKind tower) => Usable(line, tower) - line.Used;

        /// <summary>The feed a standing tower shoots by now: of the items it holds shots of, the one its row gives the most damage a second; none held: the best its line brings; -1: its counted feed.</summary>
        int FeedNow(in Building b)
        {
            var k = T.Buildings[b.Kind]; if (k.FeedByItem == null || b.Shots == null) return -1;
            int best = -1; float most = 0;
            void Try(int i) { var f = k.FeedByItem[i]; if (f != null && f.Damage * f.ShotsPerSecond > most) { most = f.Damage * f.ShotsPerSecond; best = i; } }
            for (int i = 0; i < k.FeedByItem.Length && i < b.Shots.Length; i++) if (b.Shots[i] > 0 || b.Stock != null && i < b.Stock.Length && b.Stock[i] > 0) Try(i);
            if (best >= 0) return best;
            int id = b.Id; var line = LinesOf(sim).FirstOrDefault(l => l.Towers.Contains(id));
            if (line != null) foreach (int m in line.Makers) if (St.Buildings.TryResolve(m, out int s)) foreach (int i in GoodsOf(sim, St.Buildings.Items[s])) if (Takes(k, i)) Try(i);
            return best;
        }

        /// <summary>What a standing tower's upgrades multiply its damage a second by.</summary>
        float StepScale(in Building b) => sim.World.TowerDamageScale(b) * sim.World.TowerRateScale(b);

        /// <summary>The seconds a kind walks in the reach of a standing tower before the wall (the mean over the ways); none reaches it: in the longest reach the stage allows.</summary>
        float WalkInReach(EnemyKind e)
        {
            var w = sim.World; float speed = Math.Max(0.2f, e.Speed), longest = TowerKinds().Select(k => T.Buildings[k].Range).DefaultIfEmpty(0).Max();
            var towers = Shooting(NightFloor, true).Select(x => (x.b, r: w.TowerReach(x.b))).ToList(); var ways = Ways();
            float seen = ways.Count == 0 ? 0 : (float)ways.Average(x => x.Walk.Count(q => towers.Any(t => Vec2.Dist(q, t.b.Pos) <= w.ReachAt(t.b, t.r, q) && w.InSightAt(t.b, q))));
            return (seen > 0 ? seen : longest) / speed;
        }

        /// <summary>This game's coverage for the coming night (0) or the one after (1): what the towers standing now can shoot at it.</summary>
        public Coverage CoverNight(int ahead, bool ordered = false)
        {
            int night = Math.Max(1, St.Clock.Day + ahead);
            var all = WaveRows(sim, night); var slow = BossRows(sim, night, WalkInReach); all.AddRange(slow.Keys);
            var shooting = Shooting(NightFloor, false, ordered);
            return Cover(T, sim.Content.Hero, all, (e, n) => shooting.Select(x => TowerDps(T, T.Buildings[x.b.Kind], e, n, FeedNow(x.b), true) * StepScale(x.b) * x.able * ShotShare(x.b, e, NightFloor)).ToArray(), TowerKinds(), NightFloor, WalkInReach, slow, shooting.Select(x => Pierces(T.Buildings[x.b.Kind])).ToArray(), shooting.Select(x => x.able * CracksPerSecond(FeedNow(x.b) is int fi && fi >= 0 ? T.Buildings[x.b.Kind].FeedByItem[fi] : CountedFeed(T, T.Buildings[x.b.Kind]))).ToArray());
        }

        /// <summary>The coming night's walking kind with the most life in all (its speed is the walk's); with no wave known, the rows' first walker.</summary>
        EnemyKind? MainWalker() => WaveRows(sim, Math.Max(1, St.Clock.Day)).Where(r => r.Count > 0 && !T.Enemies[r.Enemy].Flies).OrderByDescending(r => r.Count * T.Enemies[r.Enemy].Hp).Select(r => T.Enemies[r.Enemy]).FirstOrDefault()
            ?? Enumerable.Range(0, T.Enemies.Count).Select(i => T.Enemies[i]).FirstOrDefault(e => !e.Flies && e.Speed > 0);

        /// <summary>The share of the time a wall holds the coming night's monsters (no wall: of their walk) in the reach of a tower that can shoot.</summary>
        public float HeldShare()
        {
            var points = Ways().SelectMany(x => x.Hold.Count > 0 ? x.Hold : x.Walk).ToList();
            var towers = Shooting(NightFloor, true).Select(x => (x.b, r: sim.World.TowerReach(x.b))).ToList();
            return points.Count == 0 ? 0 : points.Count(q => towers.Any(t => Vec2.Dist(q, t.b.Pos) <= sim.World.ReachAt(t.b, t.r, q) && sim.World.InSightAt(t.b, q))) / (float)points.Count;
        }

        /// <summary>
        /// The gap the damage need closes next: tonight's, closed only at zero while the pile pays its best tower (waiting costs nothing then: an
        /// eighth of night 3's need let about 10 runners through with 1,700 wood unspent); an eighth of the need is let go when it cannot pay, and
        /// for the night after. Null: nothing to close.
        /// </summary>
        public (string kind, float gap, List<int> towers)? GapToClose()
        {
            // with what is already ordered: a tower counts from its order, not from its first wood (nine volleys in 45 s on one day 5)
            var tonight = CoverNight(0, true);
            if (WidestGap(tonight, 0) is string fine && ClosersOf(T, tonight, fine, TowerKinds(), 0) is var c0 && c0.Count > 0
                && TowerPriceItems(T).All(i => LacksOf(c0[0].kind, 1, i) <= 0)) return (fine, tonight.ByKind[fine].gap, c0.Select(x => x.kind).ToList());
            foreach (var cv in new[] { tonight, CoverNight(1, true) })
                if (WidestGap(cv) is string dk && ClosersOf(T, cv, dk, TowerKinds()) is var c && c.Count > 0) return (dk, cv.ByKind[dk].gap, c.Select(x => x.kind).ToList());
            return null;
        }
    }
}
