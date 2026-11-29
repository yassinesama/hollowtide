#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 18 Nov (queue 7b, Yassine's play notes): advice the screen shows once a game. The sim says when (EventType.AdviceFired), content's
    // advice.json says what (rows keyed by these ids, a {side} word filled from the event).
    public sealed partial class Sim
    {
        /// <summary>18 Nov (world, trees turning with the season): how far into its season the game is, 0 at its first dawn, 1 at its end;
        /// by days, a day's day half 0 to 0.5 of it and its night the rest. The last season of a run that ends stays at most 1.</summary>
        public float SeasonProgress
        {
            get
            {
                int per = Math.Max(1, Content.Calendar.NightsPerSeason);
                int into = Map.Endless != null || day - 1 < per * (seasonIndex + 1) ? (day - 1) % per : per - 1;
                float half = phase == Phase.Night ? 0.5f : 0f;
                return Math.Min(1f, Math.Max(0f, (into + half) / per));
            }
        }

        /// <summary>The advice ids, by the index AdviceFired carries in its Id. New ones are appended, never reordered.</summary>
        public static readonly string[] AdviceIds = { "dragon_coming", "first_ox", "day_attack", "first_bats", "early_camps" };
        const int AdviceDragon = 0, AdviceOx = 1, AdviceDayAttack = 2, AdviceBats = 3, AdviceCamps = 4;

        /// <summary>Which advice has fired this game, one bit per AdviceIds index.</summary>
        [SaveAdded(15)] int adviceFired;

        /// <summary>19 Nov, rules 57: content's advice rows fired this game (first_seen, full_moon), by their id.</summary>
        [SaveAdded(23)] HashSet<string> rowAdviceFired;

        [NotSaved] List<string> adviceIdList;

        /// <summary>
        /// 19 Nov, rules 57: every advice id by the index AdviceFired carries in its Id: AdviceIds first (0 to 4), then content's full_moon row,
        /// then its first_seen rows in file order. The screen reads the id here.
        /// </summary>
        public IReadOnlyList<string> AdviceIdList
        {
            get
            {
                if (adviceIdList == null)
                {
                    adviceIdList = new List<string>(AdviceIds);
                    if (Content.AdviceFullMoon != null) adviceIdList.Add(Content.AdviceFullMoon);
                    foreach (var (id, _) in Content.AdviceFirstSeen) adviceIdList.Add(id);
                    if (Content.AdviceBloodMoon != null) adviceIdList.Add(Content.AdviceBloodMoon);   // rules 77: last, so the others keep their index
                    foreach (var (id, _, _) in Content.AdviceNightComing) adviceIdList.Add(id);         // rules 80: after those
                    foreach (var (id, _, _) in Content.AdviceDawnHurt) adviceIdList.Add(id);            // rules 81
                    foreach (var r in Content.AdviceGuide) adviceIdList.Add(r.Id);                       // rules 163: the guide
                }
                return adviceIdList;
            }
        }

        /// <summary>A content row's advice, once a game.</summary>
        void AdviseRow(string id, Vec2 at, int side)
        {
            if (World.Rules < World.RulesAdviceRows || id == null) return;
            if (!(rowAdviceFired ??= new HashSet<string>()).Add(id)) return;
            int which = -1;
            var list = AdviceIdList;
            for (int i = AdviceIds.Length; i < list.Count; i++) if (list[i] == id) { which = i; break; }
            if (which < 0) return;
            events.Add((int)EventType.AdviceFired, which, side, 0, 0, at);
        }

        /// <summary>
        /// 19 Nov night (content, the repair lesson): a wall or gate piece, tower or building below full health, or a ruin. From rules 105 the
        /// fire is left out: nothing mends it, so a hurt fire would hold the repair lesson for good (map, 23 Nov).
        /// </summary>
        internal bool SomethingHurt()
        {
            var w = World.Walls;
            for (int i = 0; i < w.High; i++) if (w.IsAlive(i) && w.items[i].Hp < w.items[i].MaxHp) return true;
            var b = World.Buildings;
            for (int i = 0; i < b.High; i++)
            {
                if (!b.IsAlive(i)) continue;
                ref readonly Building x = ref b.items[i];
                if (x.Id == hearthfireId && World.Rules >= World.RulesFireNoMend) continue;   // it cannot be repaired
                if (x.Wrecked || (x.Hp < x.MaxHp && !x.Rising)) return true;
            }
            return false;
        }

        [NotSaved] HashSet<string> dawnLooked;   // lazy: a restored game gets no field initializers

        /// <summary>Lumber camps under this many at the first dusk: early_camps fires.</summary>
        int FewCamps => Content.FirstDayCamps;   // 25 Nov: the first day checklist's own count (limits.json "firstDayCamps"; it was 3 here, 4 there)

        /// <summary>Once a second: the first dragon, ox or flyer on the map, the first attack by day, too few camps at the first dusk.</summary>
        void AdviceStep()
        {
            if (TickCount % SimTime.TicksPerSecond != 0) return;
            GuideStep();   // rules 163 (Sim.Guide.cs)
            var e = World.Enemies;
            var t = Content.Tables;
            // 19 Nov, rules 57: content's first_seen rows, the first time an enemy of that kind is on the map.
            if (World.Rules >= World.RulesAdviceRows && Content.AdviceFirstSeen.Count > 0 && (rowAdviceFired == null || rowAdviceFired.Count < Content.AdviceFirstSeen.Count + 1))
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.IsAlive(s)) continue;
                    foreach (var (id, enemy) in Content.AdviceFirstSeen)
                        if (enemy == e.kind[s] && (rowAdviceFired == null || !rowAdviceFired.Contains(id))) AdviseRow(id, new Vec2(e.x[s], e.y[s]), EnemySide(s));
                }
            // 19 Nov night, rules 80: content's night_coming row for tonight, once, early on its day; {side} the side tonight's rift lies on.
            if (World.Rules >= World.RulesNightComing && phase == Phase.Day && Content.AdviceNightComing.Count > 0)
                foreach (var (id, night, map) in Content.AdviceNightComing)
                {
                    if (night != day || (map != null && Map.Name.IndexOf(map, System.StringComparison.OrdinalIgnoreCase) < 0)) continue;
                    if (rowAdviceFired != null && rowAdviceFired.Contains(id)) continue;
                    var at = Map.Hearthfire;
                    for (int i = 0; i < rifts.Count; i++) if (Live(i, night)) { at = rifts[i].Pos; break; }
                    AdviseRow(id, at, at.x == Map.Hearthfire.x && at.y == Map.Hearthfire.y ? -1 : SideOf(at));
                }
            // 19 Nov night, rules 81 (content, the repair lesson): a "dawn_hurt" row for night N fires at the dawn after it, only if something is hurt or a ruin.
            if (World.Rules >= World.RulesDawnHurt && phase == Phase.Day && Content.AdviceDawnHurt.Count > 0)
                foreach (var (id, night, map) in Content.AdviceDawnHurt)
                {
                    if (day != night + 1 || (map != null && Map.Name.IndexOf(map, System.StringComparison.OrdinalIgnoreCase) < 0)) continue;
                    if (rowAdviceFired != null && rowAdviceFired.Contains(id)) continue;
                    if (!(dawnLooked ??= new HashSet<string>()).Add(id)) continue;   // looked once, at the day's first second: hurt then or never
                    if (SomethingHurt()) AdviseRow(id, Map.Hearthfire, -1);
                }
            if (adviceFired == (1 << AdviceIds.Length) - 1) return;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                var k = t.Enemies[e.kind[s]];
                var at = new Vec2(e.x[s], e.y[s]);
                int side = EnemySide(s);
                if (k.BreathLength > 0 && k.BreathEverySeconds > 0) Advise(AdviceDragon, at, side: side);
                if (k.ChargeWithin > 0 && k.ChargeDamage > 0) Advise(AdviceOx, at, side: side);
                if (k.Flies) Advise(AdviceBats, at, side: side);
                if (phase == Phase.Day && !k.Stationary && e.HomeRadius[s] <= 0 && !e.Gathering[s]) Advise(AdviceDayAttack, at, side: side);
            }
            if (phase == Phase.Night && nightsSurvived == 0 && (adviceFired & (1 << AdviceCamps)) == 0)
            {
                int woods = t.NodeKinds.Find("woods"), camps = 0;
                for (int b = 0; b < World.Buildings.High; b++)
                {
                    if (!World.Buildings.IsAlive(b)) continue;
                    var bk = t.Buildings[World.Buildings.items[b].Kind];
                    if (bk.Role == BuildingRole.Extractor && bk.NodeKinds != null && System.Array.IndexOf(bk.NodeKinds, woods) >= 0) camps++;
                }
                if (camps < FewCamps) Advise(AdviceCamps, Map.Hearthfire, false);
                else adviceFired |= 1 << AdviceCamps;   // enough: never asked again
            }
        }

        void Advise(int which, Vec2 at, bool sided = true, int side = -1)
        {
            if ((adviceFired & (1 << which)) != 0) return;
            adviceFired |= 1 << which;
            if (sided && side < 0) side = SideOf(at);
            events.Add((int)EventType.AdviceFired, which, side, 0, 0, at);
        }

        /// <summary>The side of the base a point lies on: 0 north, 1 east, 2 south, 3 west.</summary>
        int SideOf(Vec2 at)
        {
            float dx = at.x - Map.Hearthfire.x, dy = at.y - Map.Hearthfire.y;
            return System.Math.Abs(dx) >= System.Math.Abs(dy) ? (dx >= 0 ? 1 : 3) : (dy >= 0 ? 0 : 2);
        }

        public static readonly string[] SideWords = { "north", "east", "south", "west" };

        /// <summary>How near the fire a rift's road is read for the side it comes in by (a map with no side word).</summary>
        const float ClearingRadius = 16f;

        [NotSaved] int[] roadSide;

        /// <summary>
        /// 18 Nov (Yassine: "Day attack from the east" while they came up the south road): the side of the base a rift's monsters come in by,
        /// 0 north, 1 east, 2 south, 3 west. The map's rifts[].side when it has one; else where the rift's road first comes within
        /// ClearingRadius of the fire (worked out once a game, the walls then standing); else where the rift lies. -1 for no such rift.
        /// </summary>
        public int RiftSide(int i)
        {
            if (i < 0 || i >= rifts.Count) return -1;
            foreach (var m in Map.Rifts)
                if (m.Name == rifts[i].Name && m.Side != null) { int w = System.Array.IndexOf(SideWords, m.Side); if (w >= 0) return w; }
            roadSide ??= new int[rifts.Count];
            if (roadSide.Length < rifts.Count) System.Array.Resize(ref roadSide, rifts.Count);
            if (roadSide[i] == 0)
            {
                var road = new System.Collections.Generic.List<Vec2>();
                World.Flow.Trace(rifts[i].Pos, road);
                int side = SideOf(rifts[i].Pos);
                foreach (var p in road) if (Vec2.Dist(p, Map.Hearthfire) <= ClearingRadius) { side = SideOf(p); break; }
                roadSide[i] = side + 1;
            }
            return roadSide[i] - 1;
        }

        /// <summary>18 Nov: the side an enemy comes in by: its own rift's when a wave brought it (RiftSide), else where it stands.</summary>
        public int EnemySide(int slot)
        {
            int tag = World.Enemies.tag[slot], ri = tag - 1;   // a wave's tag (rift + 1); the debug spawns' negative ones are not told apart from -1
            if (ri >= 0 && ri < rifts.Count) return RiftSide(ri);
            return SideOf(new Vec2(World.Enemies.x[slot], World.Enemies.y[slot]));
        }
    }
}
