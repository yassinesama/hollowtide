using System;
using System.Collections.Generic;
using System.IO;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// necro-night (11 Nov, for content's necromancer balance): a map's necromancer night played with a set defence and nothing else, and how the
    /// fight goes every 10 seconds: his health, the bosses he has called, the bodies he has raised, the enemies out, the core.
    ///   dotnet run -c Release --project tools/headless -- necro-night [--map mountain-hold.json] [--night 8] [--towers holy_tower:2]
    ///       [--units knight:4,archer:4] [--seed 1] [--seconds 900] [--fed 1]
    /// The towers stand 6 m in front of the core toward the rift that sends tonight, 4 m apart, the units 3 m in front of the core; --fed 1 tops the
    /// towers up every second (the light tower on silver), 0 fills them once. The fire cannot go out, so the run goes on to the end; the core's
    /// lowest health says how close it came. Deterministic: the last line is a hash of the numbers.
    /// </summary>
    public static class NecroNight
    {
        public static int Run(string contentDir, string[] args)
        {
            string mapFile = Arg(args, "--map", "mountain-hold.json");
            int night = int.Parse(Arg(args, "--night", "8"));
            string towers = Arg(args, "--towers", "holy_tower:2");
            string units = Arg(args, "--units", "knight:4,archer:4");
            ulong seed = ulong.Parse(Arg(args, "--seed", "1"));
            int seconds = int.Parse(Arg(args, "--seconds", "900"));
            bool fed = Arg(args, "--fed", "1") != "0";

            var map = MapData.FromFile(Path.Combine(contentDir, "maps", mapFile));
            var o = new SimOptions { IgnoreFog = true, StartLevel = 5, FireCannotGoOut = true };
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(contentDir), seed, o);
            foreach (var item in new[] { "wood", "stone", "plank", "block", "iron", "lapis", "copper", "silver", "frost_crystal" }) sim.Apply(new DebugGive(item, 5000));
            sim.Apply(new DebugBuildRadius(0));
            sim.day = night;

            var core = sim.Map.Hearthfire;
            var toward = sim.State.Rifts.Count > 0 ? sim.State.Rifts[0].Pos - core : new Vec2(0, -1);
            float len = (float)Math.Sqrt(toward.x * toward.x + toward.y * toward.y);
            toward = len > 0 ? toward * (1f / len) : new Vec2(0, -1);
            var side = new Vec2(-toward.y, toward.x);

            var placed = new List<int>();
            foreach (var (kind, count) in Spec(towers))
                for (int i = 0; i < count; i++)
                {
                    int id = PlaceNear(sim, kind, core + toward * 6f + side * (4f * (placed.Count - 0.5f)));
                    if (id == 0) { Console.WriteLine($"necro-night: no room for {kind} near the core"); return 1; }
                    placed.Add(id);
                }
            foreach (var (kind, count) in Spec(units))
            {
                var r = sim.Apply(new DebugSpawnUnit(kind, core + toward * 3f, count));
                if (!r.Ok) { Console.WriteLine($"necro-night: {kind} refused: {r}"); return 1; }
            }
            for (int i = 0; i < 20 * 60; i++) sim.Tick();                                       // the frames rise
            Feed(sim, placed);

            sim.Apply(new DebugSetPhase("Night"));
            var w = sim.World;
            int necroKind = sim.Content.Tables.FindEnemy("necromancer");
            int necro = 0, summoned = 0, raised = 0;
            float coreLow = sim.State.Hearthfire.Hp, necroMax = 0;
            int deadAt = -1;
            ulong hash = 1469598103934665603UL;
            Console.WriteLine($"necro-night: {mapFile} night {night}, towers {towers}, units {units}, {(fed ? "kept fed" : "filled once")}, seed {seed}");
            Console.WriteLine($"{"time",-7}{"necro hp",-14}{"bosses",-8}{"raised",-8}{"enemies",-9}{"core",-8}towers");
            for (int t = 1; t <= seconds * 20; t++)
            {
                foreach (var e in sim.Tick())
                {
                    if (e.Type == (int)EventType.EnemySpawned && e.Kind == necroKind && necro == 0) necro = e.Id;
                    if (e.Type == (int)EventType.Summoned) summoned++;
                    if (e.Type == (int)EventType.EnemySpawned && e.Amount == 1f) raised++;
                }
                if (necro == 0) necro = FindKind(w, necroKind);
                coreLow = Math.Min(coreLow, sim.State.Hearthfire.Hp);
                int ns = -1;
                bool alive = necro != 0 && w.Enemies.TryResolve(necro, out ns);
                if (alive) necroMax = w.Enemies.MaxHp[ns];
                if (necro != 0 && !alive && deadAt < 0) deadAt = t;
                if (fed && t % 20 == 0) Feed(sim, placed);
                if (t % 200 == 0 || (deadAt == t))
                {
                    string hp = !alive ? (necro == 0 ? "not out" : "dead") : $"{w.Enemies.Hp[ns]:0}/{necroMax:0}";
                    Console.WriteLine($"{t / 20 + " s",-7}{hp,-14}{summoned,-8}{raised,-8}{w.Enemies.Count,-9}{sim.State.Hearthfire.Hp,-8:0}{Standing(sim, placed)}/{placed.Count}{(sim.State.Clock.NightHeld ? "  night held" : "")}");
                }
                if (sim.State.Clock.Phase == Phase.Day) { Console.WriteLine($"dawn at {t / 20} s"); break; }
            }
            Console.WriteLine(deadAt > 0 ? $"necromancer dead at {deadAt / 20} s, {summoned} bosses called, {raised} bodies raised, core lowest {coreLow:0}"
                                         : $"necromancer alive at the end, {summoned} bosses called, {raised} bodies raised, core lowest {coreLow:0}");
            foreach (var v in new long[] { deadAt, summoned, raised, (long)(coreLow * 100) }) hash = (hash ^ (ulong)v) * 1099511628211UL;
            Console.WriteLine($"necro-night hash {hash:x16}");
            return 0;
        }

        static string Arg(string[] args, string name, string fallback)
        {
            int i = Array.IndexOf(args, name);
            return i >= 0 && i + 1 < args.Length ? args[i + 1] : fallback;
        }

        static IEnumerable<(string kind, int count)> Spec(string spec)
        {
            foreach (var part in spec.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var kv = part.Split(':');
                yield return (kv[0], kv.Length > 1 ? int.Parse(kv[1]) : 1);
            }
        }

        /// <summary>The kind placed at the first free spot spiralling out from want; its id, or 0.</summary>
        static int PlaceNear(Hollowtide.Game.Sim sim, string kind, Vec2 want)
        {
            for (int r = 0; r <= 12; r++)
                for (int a = 0; a < Math.Max(1, r * 6); a++)
                {
                    double ang = a * Math.PI * 2 / Math.Max(1, r * 6);
                    var p = sim.SnapBuilding(want + new Vec2((float)(Math.Cos(ang) * r), (float)(Math.Sin(ang) * r)), 2);
                    var res = sim.Apply(new PlaceBuilding(kind, p, 0));
                    if (res.Ok) return res.Id;
                }
            return 0;
        }

        static void Feed(Hollowtide.Game.Sim sim, List<int> towers)
        {
            foreach (int id in towers) sim.World.FillTower(id, 1f);
        }

        static int Standing(Hollowtide.Game.Sim sim, List<int> towers)
        {
            int n = 0;
            foreach (int id in towers) if (sim.World.Buildings.TryResolve(id, out int s) && !sim.World.Buildings.Items[s].Wrecked) n++;
            return n;
        }

        static int FindKind(World w, int kind)
        {
            for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s) && w.Enemies.Kind[s] == kind) return w.Enemies.IdOf(s);
            return 0;
        }
    }
}
