#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    public sealed partial class State
    {
        /// <summary>
        /// 23 Nov, rules 109: how many of this building kind stand (frames and ruins counted), how many may now (-1 no cap), and how many may at
        /// the next fire level (the same at the top level, or when growing changes nothing): for the build button and its "grow the fire" hint.
        /// </summary>
        public (int have, int cap, int next) BuildCap(string kind)
        {
            int k = sim.Content.Tables.FindBuilding(kind);
            if (k < 0) return (0, -1, -1);
            int level = sim.hearthfireLevel, top = sim.Content.HearthfireLevels.Count;
            return (sim.CountOf(k), sim.CapAt(k, level), sim.CapAt(k, Math.Min(level + 1, Math.Max(level, top))));
        }

        /// <summary>
        /// Ids of the buildings the Hollow destroyed, still standing as ruins in Buildings (Wrecked is true there, kind, place and rotation kept).
        /// Offer Rebuild(id) for the normal cost or Remove(id) for the full refund. Not to be confused with Ruins, the loot spots of the map.
        /// </summary>
        public IReadOnlyList<int> Wrecks => sim.World.Wrecks;

        /// <summary>The build circle around the hero, in tiles (DebugBuildRadius; 0: off). An outpost's sight circle is one too.</summary>
        public float BuildRadius => sim.HeroBuildRadius / GameContent.TileSize;
        /// <summary>17 Nov, rules 25: the orders out of range, oldest first (the one he walks to first): the command (its kind, spot, rotation, line) and the spot he must come within range of.</summary>
        public List<Sim.QueuedBuild> BuildQueue => sim.QueuedBuilds();
        /// <summary>He is walking to the first of them (false: they wait as ghosts, done when he comes within range).</summary>
        public bool WalkingToBuild => sim.WalkingToBuild;
        /// <summary>14 Nov: the centre of the hero's build circle (the hero, or the Hearthfire while he is dead). At night the circle is the
        /// small one (hero.json nightBuildRadius, the bow's range): BuildRadius is today's radius, day or night.</summary>
        public Vec2 BuildCentre => sim.BuildCentre;
        /// <summary>This spot is inside a build circle (always, when the circle is off): the ghost's "Too far".</summary>
        public bool InBuildCircle(Vec2 p) => sim.InBuildCircle(p);
        /// <summary>One row per thing rising or coming down. Reading it changes nothing and no row counts as a change to the building list.</summary>
        public ReadOnlySpan<Site> Sites => sim.World.Sites;
        /// <summary>0 to 1 for a frame, by id of a building, belt tile, fork or wall; 1 for anything else.</summary>
        public float BuildProgress(int id) => sim.World.BuildProgress(id);
        /// <summary>0 to 1 for a thing coming down, a tree too, by id; 0 for anything else.</summary>
        public float TakeDownProgress(int id) => sim.World.TakeDownProgress(id);

        public IReadOnlyList<Ruin> Ruins => sim.ruins;

        public bool LakesFrozen => sim.World.LakesFrozen;

        /// <summary>Every building kind this run loaded (at its ring), by name: the only kinds PlaceBuilding knows. A build bar should list from it.</summary>
        public IReadOnlyList<string> LoadedBuildings
        {
            get { if (loadedBuildings == null) { loadedBuildings = new List<string>(); foreach (var b in t.Buildings) loadedBuildings.Add(b.Name); } return loadedBuildings; }
        }
        List<string> loadedBuildings;

        public List<string> Unlocked()
        {
            var list = new List<string>();
            for (int k = 0; k < t.Buildings.Count; k++) if (k != sim.Content.HearthfireKind && sim.LevelReached(t.Buildings[k].Level)) list.Add(t.Buildings[k].Name);
            foreach (var w in t.Walls) if (sim.LevelReached(w.Level)) list.Add(w.Name);
            return list;
        }

        /// <summary>How many buildings show red, for the count on the top bar. Each building's own light is on it: Building.Light and Building.LightReason.</summary>
        public int RedLights => sim.World.RedLights;
        /// <summary>The light of anything by id; a belt, a fork, a wall or a gate answers None with NotLit.</summary>
        public BuildingLight LightOfId(int id, out LightReason why) => sim.World.LightOfId(id, out why);
    }
}
