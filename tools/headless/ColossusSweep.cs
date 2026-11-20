using System;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// colossus-sweep: "a big boss always has a way" (Yassine, 8 Nov). On each map the generic bot plays day 1 and builds its night one base; at dusk
    /// the waves are switched off, the night is held, and one skull colossus walks in from each rift in turn (a fresh game per rift). Per run: how it
    /// ended (reached the core: the core took its crush; died; or cut after ten minutes), and the longest time it stood still without hitting anything
    /// (standing at a building between two crushes counts as hitting). The first spot it stood still more than 3 s is printed with what is around it.
    /// Deterministic; the last line hashes the results.
    /// </summary>
    public static class ColossusSweep
    {
        static readonly string[] Maps = { "first", "mountain-hold" }   /* 19 Nov: the equilibrium and generated maps were set aside (retired/maps) */;
        const string Boss = "skull_colossus";
        const int CapSeconds = 600;
        const float StallSeconds = 3f;
        static readonly bool Every = Environment.GetEnvironmentVariable("COLOSSUS_EVERY") == "1";

        public static int Run(string contentDir)
        {
            var set = ContentSet.FromDirectory(contentDir);
            ulong hash = 1469598103934665603UL;
            int bad = 0;
            bool firstStuckShown = false;
            Console.WriteLine($"colossus sweep: one {Boss} per rift at night 1, after the generic bot's day 1. Stall: still over {StallSeconds} s without hitting anything");
            Console.WriteLine($"{"map",-15}{"rift",-6}{"result",-18}{"longest still",-15}stalls over {StallSeconds} s");
            foreach (var name in Maps)
            {
                var map = MapData.FromFile(Path.Combine(contentDir, "maps", name + ".json"));
                int rifts = Hollowtide.Game.Sim.Create(map, set, 1).State.Rifts.Count;
                for (int r = 0; r < rifts; r++)
                {
                    var res = One(map, set, r, !firstStuckShown);
                    if (res.StuckLine != null && !Every) firstStuckShown = true;
                    Console.WriteLine($"{name,-15}{r,-6}{res.Result,-18}{res.LongestStill,-15:0.0}{res.Stalls,-8}crushes {res.Crushes}");
                    if (res.StuckLine != null) Console.WriteLine("    longest stall began: " + res.StuckLine);
                    if (res.Stalls > 0 || res.Result.StartsWith("cut")) bad++;
                    hash = (hash ^ (ulong)(res.LongestStill * 20)) * 1099511628211UL;
                    hash = (hash ^ (ulong)res.Result.GetHashCode()) * 1099511628211UL;
                }
            }
            Console.WriteLine(bad == 0 ? "every colossus reached the core or died, none stood still over 3 s" : $"{bad} runs stalled or never got there");
            Console.WriteLine($"colossus hash {hash:x16}");
            return 0;
        }

        struct Outcome { public int Crushes; public string Result; public float LongestStill; public int Stalls; public string StuckLine; }

        static Outcome One(MapData map, ContentSet set, int rift, bool wantStuck)
        {
            var sim = Hollowtide.Game.Sim.Create(map, set, 1, new SimOptions { FireCannotGoOut = true });
            var bot = new Bot(sim, generic: true);
            while (sim.State.Clock.Phase == Phase.Day && sim.TickCount < 20 * 60 * 30) { bot.Step(); sim.Tick(); }
            sim.Apply(new DebugWaveMultiplier(0));
            var w = sim.World;
            int kind = sim.Content.Tables.FindEnemy(Boss);
            var spawn = sim.Apply(new DebugSpawnEnemy(Boss, rift, 1));
            var o = new Outcome { Result = "cut" };
            if (!spawn.Ok) { o.Result = "no spawn " + spawn.Reason; return o; }
            bool reached = false;
            w.OnCoreHurt = (k, d) => { if (k == kind) reached = true; };
            int id = 0;
            for (int i = 0; i < w.Enemies.High; i++) if (w.Enemies.IsAlive(i) && w.Enemies.Kind[i] == kind) id = w.Enemies.IdOf(i);
            Vec2 anchor = default;
            int anchorTick = 0, lastHit = 0, stillTicks = 0;
            int crushEvery = (int)(sim.Content.Tables.Enemies[kind].SmashEverySeconds * 20) + 10;
            string stallDesc = null;
            bool inStall = false;
            for (int t = 1; t <= CapSeconds * 20; t++)
            {
                bot.Step();
                foreach (var e in sim.Tick())
                    if (id != 0 && e.Id == id && (e.Type == CoreEvents.GroundCrushed || e.Type == CoreEvents.AttackWindup)) { lastHit = t; o.Crushes += e.Type == CoreEvents.GroundCrushed ? 1 : 0; }
                if (sim.State.Clock.Phase != Phase.Night) sim.Apply(new DebugSetPhase("Night"));
                if (reached) { o.Result = $"reached {t / 20}s"; break; }
                if (id == 0) for (int i = 0; i < w.Enemies.High; i++) if (w.Enemies.IsAlive(i) && w.Enemies.Kind[i] == kind) id = w.Enemies.IdOf(i);
                if (id == 0) { if (t > 20 * 5) { o.Result = "never came"; break; } continue; }
                if (!w.Enemies.TryResolve(id, out int s)) { o.Result = $"died {t / 20}s"; break; }
                var pos = new Vec2(w.Enemies.X[s], w.Enemies.Y[s]);
                if (t == 1 || Vec2.Dist(pos, anchor) > 0.3f) { anchor = pos; anchorTick = t; inStall = false; }
                // Standing at something and crushing it every 8 s is hitting, not a stall.
                if (w.Enemies.State[s] == (byte)EnemyState.Attacking && lastHit > 0 && t - lastHit <= crushEvery) lastHit = t;
                int still = t - Math.Max(anchorTick, lastHit);
                if (still > StallSeconds * 20 && !inStall)
                {
                    inStall = true;
                    o.Stalls++;
                    stallDesc = Describe(sim, s, kind, pos, t);
                }
                if (inStall && still > stillTicks) { stillTicks = still; o.StuckLine = wantStuck ? stallDesc : null; }
                if (still <= StallSeconds * 20) inStall = false;
            }
            o.LongestStill = stillTicks / 20f;
            return o;
        }

        static string Describe(Hollowtide.Game.Sim sim, int s, int kind, Vec2 pos, int t)
        {
            var w = sim.World;
            int cell = w.Grid.CellOf(pos);
            var field = w.FieldAt(kind, cell);
            bool wide = field == w.FieldFor(kind) && field.Fallback != null;
            int next = field.NextCell(cell);
            string around = "";
            if (next >= 0) around = $" next cell terrain {w.Grid.terrain[next]} tree {(w.Grid.tree[next] ? 1 : 0)} solid {(w.Grid.Solid(next, false) ? 1 : 0)} cliff {(w.Grid.CliffBetween(cell, next) ? 1 : 0)} wall {w.Grid.WallBetween(cell, next)} blocker {w.Grid.blocker[next]}";
            string target = w.Enemies.TargetId[s] == 0 ? "none" : $"{w.Enemies.TargetId[s]} (kind of id {Ids.Kind(w.Enemies.TargetId[s])})";
            if (w.Buildings.TryResolve(w.Enemies.TargetId[s], out int tb))
            {
                ref readonly Building b = ref w.Buildings.items[tb];
                target += $" a {sim.Content.Tables.Buildings[b.Kind].Name} at ({b.Pos.x:0.0}, {b.Pos.y:0.0}) half {b.Half} hp {b.Hp:0} wrecked {b.Wrecked} rising {b.Rising} protected {b.Protected} goal {b.Id == w.GoalId}";
            }
            if (w.Walls.TryResolve(w.Enemies.TargetId[s], out int tw))
            {
                ref readonly Wall x = ref w.Walls.items[tw];
                target += $" a {sim.Content.Tables.Walls[x.Kind].Name} wall ({x.From.x:0.0}, {x.From.y:0.0}) to ({x.To.x:0.0}, {x.To.y:0.0}) hp {x.Hp:0} of {x.MaxHp:0} gap {World.DistPointSegment(pos, x.From, x.To):0.0}";
            }
            target += $" ability in {w.Enemies.abilityIn[s]:0.0} chase {w.Enemies.chaseId[s]}";
            return $"t={t / 20}s at ({pos.x:0.0}, {pos.y:0.0}) cell terrain {w.Grid.terrain[cell]} state {w.Enemies.state[s]} target {target} road {(wide ? "wide" : "point")} dist {(field.Distance[cell] == FlowField.Unreachable ? "none" : field.Distance[cell].ToString())} core at {Vec2.Dist(pos, w.GoalPos):0.0} m;" + around;
        }
    }
}
