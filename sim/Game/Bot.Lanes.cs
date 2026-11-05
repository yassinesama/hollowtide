using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // A palisade line across the lane a few metres in front of every belt of ours the enemies walk over, so a breaker meets the
    // palisade before the belt and the walkers take the long way round or chew on wood instead of on the factory.
    public sealed partial class Bot
    {
        readonly List<Vec2> laneWalls = new List<Vec2>();
        /// <summary>Belt pieces that already have their lane wall: once per belt, whatever the road does after the wall bends it.</summary>
        readonly HashSet<int> guardedBelts = new HashSet<int>();
        int laneCheckDay;

        /// <summary>The walkers' road from a rift to the fire, as cell centres, following their flow field.</summary>
        List<Vec2> Lane(Vec2 rift)
        {
            var w = sim.World;
            int kind = sim.Content.Tables.FindEnemy("runner");
            if (kind < 0) kind = 0;
            var field = w.FieldFor(kind);
            var path = new List<Vec2>();
            int c = w.Grid.CellOf(rift);
            for (int i = 0; i < 400 && c >= 0; i++)
            {
                path.Add(w.Grid.CellCentre(c));
                if (field.Distance[c] == 0) break;
                c = field.NextCell(c);
            }
            return path;
        }

        /// <summary>Once a day, where a lane meets one of our belts, a 6 m palisade across the lane 4 m before it on the rift side.</summary>
        void GuardLaneBelts()
        {
            var st = sim.State;
            if (laneCheckDay == st.Clock.Day) return;
            int wood = st.ItemIndex("wood");
            if (st.PileByItem[wood] < WoodReserve + 15) return;
            if (sim.Content.Tables.FindWall("palisade") < 0) { laneCheckDay = st.Clock.Day; return; }
            foreach (var rift in st.Rifts)
            {
                if (!rift.Open) continue;
                var lane = Lane(rift.Pos);
                for (int i = 2; i < lane.Count; i++)
                {
                    if (Vec2.Dist(lane[i], st.Hearthfire.Pos) < 6) break; // the last metres are the fire's own business
                    int piece = BeltPieceNear(lane[i], 1.5f);
                    if (piece == 0) continue;
                    if (guardedBelts.Contains(piece)) { i += 4; continue; } // walled once already: the road bending round that wall is not a new crossing
                    bool guardedNear = false;
                    foreach (var wp in laneWalls) if (Vec2.Dist(wp, lane[i]) < 8f) guardedNear = true;
                    if (guardedNear) { i += 4; continue; }
                    // Step back about 4 m along the lane, toward the rift.
                    int back = Math.Max(1, i - 2);
                    var at = lane[back];
                    var along = (lane[Math.Min(lane.Count - 1, back + 1)] - lane[back - 1]).Normalized;
                    if (along.LengthSq < 0.5f) continue;
                    var across = Math.Abs(along.x) > Math.Abs(along.y) ? new Vec2(0, 1) : new Vec2(1, 0); // walls run along tile edges
                    bool known = false;
                    foreach (var p in laneWalls) if (Vec2.Dist(p, at) < 4) known = true;
                    if (known) { i += 4; continue; }
                    var cmd = new PlaceWall(at - across * 3, at + across * 3, "palisade");
                    if (OnPlannedSpot(cmd.From, cmd.To)) { i += 2; continue; } // never wall off a spot the plan still needs
                    var r = sim.Apply(cmd);
                    if (r.Ok)
                    {
                        laneWalls.Add(at);
                        guardedBelts.Add(piece);
                        var g = groups.Find(x => x.Name == "palisades");
                        g?.Steps.Add(new PlanStep { Command = cmd, Id = r.Id, Done = true });
                        Log.Add($"t={st.Clock.Tick / 20,4}s palisade across the lane at {at}, in front of a belt");
                        return; // one a second is enough
                    }
                    i += 4; // blocked here (a belt, a building): try further along
                }
            }
            laneCheckDay = st.Clock.Day;
        }

        /// <summary>True when a wall from a to b would cross a building the plan has not placed yet.</summary>
        bool OnPlannedSpot(Vec2 a, Vec2 b)
        {
            foreach (var g in groups)
            {
                if (g.Skipped) continue;
                foreach (var step in g.Steps)
                {
                    if (step.Done) continue;
                    if (step.Command is PlaceBuilding pb && World.DistPointSegment(pb.Pos, a, b) < 3f) return true;
                    if (step.Command is PlaceBelt pl)
                        for (int i = 0; i + 1 < pl.Points.Count; i++)
                            for (int k = 0; k <= 4; k++)
                            {
                                var q = pl.Points[i] + (pl.Points[i + 1] - pl.Points[i]) * (k / 4f);
                                if (World.DistPointSegment(q, a, b) < 1f) return true;
                            }
                }
            }
            if (BossLane && (World.DistPointSegment(new Vec2(-7, -4), a, b) < 3f || World.DistPointSegment(new Vec2(14, 2), a, b) < 3f)) return true;
            return false;
        }

        /// <summary>The id of a belt piece within r of p, or 0.</summary>
        int BeltPieceNear(Vec2 p, float r)
        {
            var belts = sim.State.Belts;
            for (int s = 0; s < belts.High; s++)
                if (belts.IsAlive(s) && World.DistPointSegment(p, belts.Items[s].From, belts.Items[s].To) <= r) return belts.Items[s].Id;
            return 0;
        }
    }
}
