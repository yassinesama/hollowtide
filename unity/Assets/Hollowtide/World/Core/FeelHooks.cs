using System;
using System.Collections.Generic;
using Hollowtide.Bridge;
using UnityEngine;

namespace Hollowtide.World
{
    // Hooks for the "feel" layer (shift-feel, World/Feel/): one C# event per thing that happens in
    // the world, with ids and world positions, plus lookups for the transform of the hero, a building
    // or a node and for the look of any item. Subscribe from your own MonoBehaviour; nothing here
    // needs changing to add a new effect. Raised once per frame on the main thread by WorldGame,
    // after the snapshot for the frame is taken. Positions are world space (Unity metres, y up).
    // The full list with examples: World/Core/FeelHooks.md.
    public static class FeelHooks
    {
        // A building went down. (id, kind, where)
        public static event Action<int, string, Vector3> BuildingPlaced;
        // An item came in by belt to a building. (building id, item, building position)
        public static event Action<int, string, Vector3> BeltItemArrived;
        // A building made an item (a drill, a refiner, a fletcher). (building id, item, building position)
        public static event Action<int, string, Vector3> BuildingProduced;
        // One item went onto the hero's back. (item, source id: node or building, from, to = the hero)
        public static event Action<string, int, Vector3, Vector3> HeroLoaded;
        // One item gathered by hand from a node, a swing's worth. (node id, item, node position)
        public static event Action<int, string, Vector3> HeroGatherTick;
        // One item left the hero's back. (item, target id, from = the hero, to = the target)
        public static event Action<string, int, Vector3, Vector3> HeroUnloaded;
        // A column on his back just reached its limit. (item)
        public static event Action<string> HeroStackFull;
        // The Hearthfire pile grew or shrank. (item, count, from, to): added flies from the hero or
        // the building that brought it to the fire; spent flies from the fire to what was built.
        public static event Action<string, int, Vector3, Vector3> PileAdded;
        public static event Action<string, int, Vector3, Vector3> PileSpent;
        // A tower shot. (tower id, projectile kind, items left in its hoppers)
        public static event Action<int, string, int> TowerFired;
        // A building's reason to be idle changed. (building id, before, after): "", node_empty,
        // waiting_for_input, output_full, frozen ("" means working).
        public static event Action<int, string, string> BuildingStallChanged;

        // Lookups. Null when the thing is not on the map.
        public static Transform Hero => hero?.Invoke();
        public static Transform Building(int id) => building?.Invoke(id);
        public static Transform Node(int simNodeId) => node?.Invoke(simNodeId);
        // The item's look on belts and on the hero: mesh, material, scale, lift above the belt.
        public static BeltRenderer.ItemLook? Item(string name)
        {
            if (itemNames == null || itemLooks == null) return null;
            for (int i = 0; i < itemNames.Count && i < itemLooks.Count; i++) if (itemNames[i] == name) return itemLooks[i];
            return null;
        }

        // Filled by WorldGame.
        internal static Func<Transform> hero;
        internal static Func<int, Transform> building;
        internal static Func<int, Transform> node;
        internal static IReadOnlyList<string> itemNames;
        internal static IReadOnlyList<BeltRenderer.ItemLook> itemLooks;

        static readonly Dictionary<int, byte> stallBefore = new Dictionary<int, byte>();
        static readonly Dictionary<int, Vector3> buildingAt = new Dictionary<int, Vector3>();
        static readonly Dictionary<int, int> towerAmmo = new Dictionary<int, int>();
        static int[] pileBefore;
        static int stackA, stackB;
        static readonly string[] StallNames = { "", "node_empty", "waiting_for_input", "output_full", "frozen" };

        internal static void Reset() { stallBefore.Clear(); buildingAt.Clear(); towerAmmo.Clear(); pileBefore = null; stackA = stackB = 0; }

        // Called by WorldGame once per frame.
        internal static void Raise(RenderSnapshot s, IReadOnlyList<WorldEvent> events, ISimSource sim)
        {
            buildingAt.Clear();
            for (int i = 0; i < s.BuildingCount; i++)
            {
                buildingAt[s.BuildingId[i]] = WorldKit.ToWorld(s.BuildingX[i], s.BuildingY[i]);
                int hn = s.HopperN[i], left = 0;
                for (int h = 0; h < hn; h++) left += s.HopperCount[i * RenderSnapshot.MaxHoppers + h];
                towerAmmo[s.BuildingId[i]] = left;
            }
            var heroAt = WorldKit.ToWorld(s.HeroX, s.HeroY, 1.4f);
            var fire = WorldKit.ToWorld(s.HearthX, s.HearthY, 1f);
            Vector3 lastUnloadFrom = fire, lastPlacedAt = heroAt;
            bool unloadedToFire = false;

            foreach (var e in events)
            {
                var at = WorldKit.ToWorld(e.X, e.Y);
                switch (e.Type)
                {
                    case EventTypes.BuildingPlaced:
                        lastPlacedAt = buildingAt.TryGetValue(e.Id, out var bp) ? bp : at;
                        BuildingPlaced?.Invoke(e.Id, Name(sim.BuildingNames, e.Kind), lastPlacedAt);
                        break;
                    case EventTypes.ItemArrived:
                        BeltItemArrived?.Invoke(e.Id, Name(sim.ItemNames, e.Kind), buildingAt.TryGetValue(e.Id, out var ba) ? ba : at);
                        break;
                    case EventTypes.ItemProduced:
                        BuildingProduced?.Invoke(e.Id, Name(sim.ItemNames, e.Kind), buildingAt.TryGetValue(e.Id, out var bpr) ? bpr : at);
                        break;
                    case EventTypes.HeroLoaded:
                    {
                        string item = Name(sim.ItemNames, e.Kind);
                        Vector3 from = buildingAt.TryGetValue(e.Other, out var src) ? src : NodeAt(sim, e.Other, at);
                        HeroLoaded?.Invoke(item, e.Other, from, heroAt);
                        if (!buildingAt.ContainsKey(e.Other)) HeroGatherTick?.Invoke(e.Other, item, from);
                        break;
                    }
                    case EventTypes.HeroUnloaded:
                    {
                        string item = Name(sim.ItemNames, e.Kind);
                        Vector3 to = e.Other == s.HearthId ? fire : buildingAt.TryGetValue(e.Other, out var dst) ? dst : at;
                        HeroUnloaded?.Invoke(item, e.Other, heroAt, to);
                        if (e.Other == s.HearthId) { unloadedToFire = true; lastUnloadFrom = heroAt; }
                        break;
                    }
                    case EventTypes.ShotFired:
                        TowerFired?.Invoke(e.Id, Name(sim.ProjectileNames, e.Kind), towerAmmo.TryGetValue(e.Id, out var left) ? left : 0);
                        break;
                }
            }

            // Stall changes.
            for (int i = 0; i < s.BuildingCount; i++)
            {
                int id = s.BuildingId[i];
                byte now = s.BuildingStall[i];
                if (stallBefore.TryGetValue(id, out var was) && was != now)
                    BuildingStallChanged?.Invoke(id, StallNames[Math.Min((int)was, 4)], StallNames[Math.Min((int)now, 4)]);
                stallBefore[id] = now;
            }

            // A column reached its limit.
            int a = s.HeroStackCountA, b = s.HeroStackCountB, max = s.HeroStackMax;
            if (a >= max && stackA < max) HeroStackFull?.Invoke(Name(sim.ItemNames, s.HeroStackItemA));
            if (b >= max && stackB < max) HeroStackFull?.Invoke(Name(sim.ItemNames, s.HeroStackItemB));
            stackA = a; stackB = b;

            // The pile at the fire.
            if (pileBefore == null || pileBefore.Length != s.Pile.Length) pileBefore = (int[])s.Pile.Clone();
            for (int k = 0; k < s.Pile.Length && k < sim.ItemNames.Count; k++)
            {
                int d = s.Pile[k] - pileBefore[k];
                if (d > 0) PileAdded?.Invoke(sim.ItemNames[k], d, unloadedToFire ? lastUnloadFrom : fire + Vector3.up * 3f, fire);
                else if (d < 0) PileSpent?.Invoke(sim.ItemNames[k], -d, fire, lastPlacedAt);
                pileBefore[k] = s.Pile[k];
            }
        }

        static Vector3 NodeAt(ISimSource sim, int simNodeId, Vector3 fallback)
        {
            foreach (var n in sim.Map.Nodes) if (n.SimId == simNodeId) return WorldKit.ToWorld(n.X, n.Y);
            return fallback;
        }

        static string Name(IReadOnlyList<string> list, int i) => i >= 0 && i < list.Count ? list[i] : null;
    }
}
