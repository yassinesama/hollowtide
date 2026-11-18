using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // The build circle: everything placed or taken down stands within reach of the hero or inside an outpost's sight. What the map places
    // when it loads goes straight to the World and never comes through here, so it is exempt and stands finished.
    public sealed partial class Sim
    {
        /// <summary>In world units; 0 is off (the equilibrium world, the bots, DebugBuildRadius).</summary>
        internal float buildRadius;

        /// <summary>14 Nov: the rules level this game's log began with (World.Rules then): its header keeps saying so.</summary>
        [field: SaveAdded] internal int BeganRules { get; set; } = World.RulesNow;

        /// <summary>14 Nov: the hero's circle now, in world units: the day's, or at night (and in winter by day) the small one; 0 off.</summary>
        internal float HeroBuildRadius
        {
            get
            {
                if (buildRadius <= 0) return 0;
                if (World.Rules >= World.RulesWalkToBuild)
                {
                    // 17 Nov (Yassine: "huge as it is during the day. Then as the night goes on it goes lower. Down to what we have now for the
                    // night. Starting from the winter."): the day's by day; at night the day's, and from the first winter on shrinking evenly
                    // to the night's over nightShrinkSeconds (0: the whole night, its cap).
                    float floor = TechAtLeast(TechEffects.NightBuildRadius, Content.Hero.NightBuildRadius);   // 18 Nov: Night Builder
                    if (phase != Phase.Night || !nightShrinks || floor <= 0 || floor >= buildRadius) return buildRadius;
                    float over = Content.Hero.NightShrinkSeconds > 0 ? Content.Hero.NightShrinkSeconds * SimTime.TicksPerSecond : PhaseTicks(Phase.Night);
                    float t = System.Math.Min(1f, System.Math.Max(0f, (TickCount - nightStartTick) / System.Math.Max(1f, over)));
                    return buildRadius + (floor - buildRadius) * t;
                }
                float small = 0;
                if (phase == Phase.Night && World.Rules >= World.RulesNightCircle) small = Content.Hero.NightBuildRadius;
                else if (World.Rules >= World.RulesColdCircle && Season.Name == "winter") small = Content.Hero.WinterBuildRadius;   // 14 Nov: winter days too
                return small > 0 ? System.Math.Min(buildRadius, small) : buildRadius;
            }
        }

        /// <summary>17 Nov, rules 25: the season the nights' shrinking build range starts from (hero.json nightShrinkFrom) has come.</summary>
        [SaveAdded(9)] internal bool nightShrinks;

        /// <summary>The centre of the hero's circle: the hero, or while he is dead the Hearthfire, where he comes back.</summary>
        internal Vec2 BuildCentre => HeroAlive && HeroSlot(out int h) ? new Vec2(World.Units.x[h], World.Units.y[h]) : Map.Hearthfire;

        /// <summary>The refusal for a spot outside every circle: too_far_at_night when the day's circle would have taken it.</summary>
        internal string FarWhy(Vec2 p) => HeroBuildRadius < buildRadius && Vec2.DistSq(BuildCentre, p) <= buildRadius * buildRadius ? (phase == Phase.Night ? Reasons.TooFarAtNight : Reasons.TooFarInWinter) : Reasons.TooFar;

        /// <summary>While the hero is dead the circle waits on the Hearthfire, where he comes back.</summary>
        internal bool InBuildCircle(Vec2 p)
        {
            if (buildRadius <= 0 || ignoreBuildRange) return true;
            float r = HeroBuildRadius;
            if (Vec2.DistSq(BuildCentre, p) <= r * r) return true;
            if (Content.OutpostKind < 0) return false;
            float r2 = Content.OutpostReveal * Content.OutpostReveal;
            var b = World.Buildings;
            for (int s = 0; s < b.High; s++)
                if (b.IsAlive(s) && !b.items[s].Wrecked && !b.items[s].Rising && b.items[s].Kind == Content.OutpostKind && Vec2.DistSq(b.items[s].Pos, p) <= r2) return true;
            return false;
        }

        /// <summary>
        /// A belt's points cut to its first stretch inside a build circle, tile by tile: the points themselves when it is all inside, null when
        /// not two touching tiles of it are.
        /// </summary>
        IReadOnlyList<Vec2> InsideCircle(IReadOnlyList<Vec2> points, out bool cut)
        {
            cut = false;
            if (buildRadius <= 0) return points;
            var cells = new List<int>();
            if (!World.BeltCells(points, cells)) return points; // the shape's own refusal comes from CheckBelt
            int from = 0;
            while (from < cells.Count && !InBuildCircle(World.Grid.CellCentre(cells[from]))) from++;
            int to = from;
            while (to + 1 < cells.Count && InBuildCircle(World.Grid.CellCentre(cells[to + 1]))) to++;
            if (from == 0 && to == cells.Count - 1) return points;
            if (from >= cells.Count || to == from) return null;
            cut = true;
            var inside = new List<Vec2>(to - from + 1);
            for (int i = from; i <= to; i++) inside.Add(World.Grid.CellCentre(cells[i]));
            return inside;
        }

        /// <summary>One thing, already checked: a frame goes at once with its whole price back, anything else starts on its clock, a kind that takes no time goes at once.</summary>
        void TakeDown(int id)
        {
            if (World.ComingDown(id)) return;                            // 12 Nov: already on its way down; only CancelTakeDown calls it off
            bool frame = World.Rising(id);
            float seconds = World.TakeDownSeconds(id);
            if (!frame && seconds > 0) { World.StartTakeDown(id, seconds, events); return; }
            World.PlaceOf(id, out var pos);
            int bridge = World.IsBridge(id) ? 1 : 0;
            int kind = Ids.Kind(id) == Ids.KindBuilding && World.Buildings.TryResolve(id, out int b) ? World.Buildings.items[b].Kind : Ids.Kind(id) == Ids.KindWall && World.Walls.TryResolve(id, out int w) ? World.Walls.items[w].Kind : -1;
            World.DropSite(id);
            World.Remove(id, true, events);
            if (frame) events.Add((int)EventType.TakeDownDone, id, kind, bridge, 0, pos);
        }
    }
}
