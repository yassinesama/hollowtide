using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Game;

namespace Hollowtide.Headless
{
    /// <summary>
    /// A simple player for the first map. It only reads State and sends commands, like the screen would.
    /// Plan, in order: a drill on the north woods feeds a storehouse (so the pile grows), a drill on the north east woods feeds a fletcher,
    /// the fletcher feeds two arrow towers (one per lane), then an iron drill and a forge feed iron into the fletcher so it makes iron
    /// arrows that pierce the husks' plate. Anything the Hollow destroy is rebuilt when the pile allows.
    /// By day the hero gathers what the next build lacks (stone into the storehouse) or wood for the fire; at night he stands by the
    /// busier tower so his aura speeds it up. Every decision depends only on State, so two runs with the same seed match.
    /// </summary>
    public sealed class Bot
    {
        sealed class Step { public Command Command; public int Id; public bool Done; }

        readonly Hollowtide.Game.Sim sim;
        readonly List<Step> plan = new List<Step>();
        int storehouseId, westTowerId, eastTowerId;
        int heroCooldown;
        string lacking;
        public readonly List<string> Log = new List<string>();

        public Bot(Hollowtide.Game.Sim sim)
        {
            this.sim = sim;
            Add(new PlaceBuilding("drill", V(-8, 11), 0));                                     // woods_n
            Add(new PlaceBelt(new List<Vec2> { V(-8, 10), V(-8, 6) }));
            Add(new PlaceBuilding("storehouse", V(-8, 4.5f), 0));
            Add(new PlaceBuilding("drill", V(9, 13), 0));                                      // woods_ne
            Add(new PlaceBelt(new List<Vec2> { V(9, 12), V(9, 8) }));
            Add(new PlaceBuilding("fletcher", V(9, 7), 0));
            Add(new PlaceBelt(new List<Vec2> { V(8, 7), V(-4, 7), V(-4, 0) }));                // fletcher to the west tower
            Add(new PlaceBelt(new List<Vec2> { V(10, 7), V(11, 7), V(11, 0) }));               // fletcher to the east tower
            Add(new PlaceBuilding("arrow_tower", V(-4, -1), 0));
            Add(new PlaceBuilding("arrow_tower", V(11, -1), 0));
            Add(new PlaceBuilding("drill", V(-3, -17), 0));                                    // iron_near
            Add(new PlaceBelt(new List<Vec2> { V(-3, -16), V(-3, -13) }));
            Add(new PlaceBuilding("forge", V(-3, -12), 0));
            Add(new PlaceBelt(new List<Vec2> { V(-2, -12), V(6, -12), V(6, 6.5f), V(8, 6.5f) })); // iron into the fletcher
        }

        void Add(Command c) => plan.Add(new Step { Command = c });
        static Vec2 V(float x, float y) => new Vec2(x, y);

        public void Tick()
        {
            var st = sim.State;
            if (st.Clock.Tick % SimTime.TicksPerSecond == 0) BuildStep();
            HeroStep();
        }

        void BuildStep()
        {
            var st = sim.State;
            lacking = null;
            foreach (var step in plan)
            {
                if (step.Done && Alive(step)) continue;
                if (step.Done) Log.Add($"t={st.Clock.Tick / 20,4}s lost the {Describe(step.Command)}, rebuilding");
                step.Done = false;
                var r = sim.Apply(step.Command);
                if (r.Ok)
                {
                    step.Done = true;
                    step.Id = r.Id;
                    Log.Add($"t={st.Clock.Tick / 20,4}s built {Describe(step.Command)}");
                    if (step.Command is PlaceBuilding pb)
                    {
                        if (pb.Kind == "storehouse") storehouseId = r.Id;
                        if (pb.Kind == "arrow_tower") { if (pb.Pos.x < 0) westTowerId = r.Id; else eastTowerId = r.Id; }
                    }
                    continue;
                }
                if (r.Reason.StartsWith("not_enough_")) { lacking = r.Reason.Substring("not_enough_".Length); return; }
                // Blocked (an enemy corpse never blocks; a leftover piece of belt might): try again next second.
                return;
            }
        }

        bool Alive(Step s)
        {
            var st = sim.State;
            switch (Ids.Kind(s.Id))
            {
                case Ids.KindBuilding: return st.Buildings.TryResolve(s.Id, out _);
                case Ids.KindBelt: return st.Belts.TryResolve(s.Id, out _);
                default: return true;
            }
        }

        void HeroStep()
        {
            var st = sim.State;
            var h = st.Hero;
            if (h.State == HeroState.Dead) return;
            if (heroCooldown > 0) { heroCooldown--; return; }
            heroCooldown = 10; // think twice a second

            if (st.Clock.Phase == Phase.Night)
            {
                int towerId = WestHasMoreEnemies() ? westTowerId : eastTowerId;
                if (towerId == 0) towerId = westTowerId != 0 ? westTowerId : eastTowerId;
                if (towerId != 0 && st.Buildings.TryResolve(towerId, out int ts))
                {
                    var p = st.Buildings.Items[ts].Pos + new Vec2(0, -2.5f);
                    if (Vec2.Dist(h.Pos, p) > 1.5f) sim.Apply(new HeroMove(p));
                }
                return;
            }

            if (h.State == HeroState.Gathering || h.State == HeroState.Unloading || h.State == HeroState.Loading) return;
            if (h.StackCount > 0)
            {
                string item = st.ItemName(h.StackItem);
                int target = item == "wood" && lacking != "wood" ? st.Hearthfire.Id : storehouseId;
                if (target != 0 && sim.Apply(new HeroUnload(target)).Ok) return;
            }
            if (h.State == HeroState.Walking) return;
            // Gather what the next build lacks; otherwise wood for the fire.
            string node = lacking == "stone" ? "quarry_e" : lacking == "iron" ? "iron_near" : "woods_s";
            if (storehouseId == 0 && lacking != null) node = "woods_s";
            int nodeId = NodeId(node);
            if (nodeId == 0) nodeId = NodeId("woods_sw");
            if (nodeId != 0) sim.Apply(new HeroGather(nodeId));
        }

        bool WestHasMoreEnemies()
        {
            var e = sim.State.Enemies;
            int west = 0, east = 0;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                if (e.X[s] < 0) west++; else east++;
            }
            return west >= east;
        }

        int NodeId(string name)
        {
            int index = sim.Map.Nodes.FindIndex(n => n.Name == name);
            if (index < 0) return 0;
            var nodes = sim.State.Nodes;
            int seen = 0;
            for (int s = 0; s < nodes.High; s++)
            {
                if (!nodes.IsAlive(s) || nodes.Items[s].Kind < 0) continue;
                if (seen++ == index) return nodes.Items[s].Remaining >= 1 ? nodes.Items[s].Id : 0;
            }
            return 0;
        }

        static string Describe(Command c) => c switch
        {
            PlaceBuilding b => $"{b.Kind} at {b.Pos}",
            PlaceBelt b => $"belt {string.Join(" to ", b.Points)}",
            _ => c.GetType().Name,
        };
    }
}
