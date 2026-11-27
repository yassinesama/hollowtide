using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // Links: who feeds whom along the belts, worked out again when something changes (Relink).
    public sealed partial class World
    {
        // ----- links -----

        /// <summary>Works out every belt tile's look and what every tile, fork and building gives into. Runs at the tick after a change.</summary>
        void Relink()
        {
            linksDirty = false;
            LinkVersion++;
            for (int s = 0; s < Buildings.High; s++)
                if (Buildings.IsAlive(s))
                {
                    ref Building b = ref Buildings.items[s]; b.OutWayCount = 0; b.InPieceCount = 0; b.InFromCount = 0; b.InForkCount = 0; b.BeltsIn = 0;
                    for (int i = 0; i < b.CrossCount; i++) b.Crossing[i].Way = -1; // a junction's items choose their way out again
                }
            for (int p = 0; p < BeltPieces.High; p++)
            {
                if (!BeltPieces.IsAlive(p)) continue;
                ref BeltPiece q = ref BeltPieces.items[p];
                q.In = (byte)InSide(q.Cell, q.Out);
                SetBeltEnds(ref q);
            }
            for (int p = 0; p < BeltPieces.High; p++)
            {
                if (!BeltPieces.IsAlive(p)) continue;
                ref BeltPiece q = ref BeltPieces.items[p];
                q.NextType = BeltNext.None; q.NextSlot = -1;
                int back = Opposite(q.Out);
                int n = Neighbour(q.Cell, q.Out);
                if (n < 0 || BeltBars(q.Cell, n)) continue;
                if (forkAt[n] > 0) { q.NextType = BeltNext.Splitter; q.NextSlot = forkAt[n] - 1; continue; }
                if (beltAt[n] > 0)
                {
                    int touched = PieceTouching(n, back);
                    ref readonly BeltPiece t = ref BeltPieces.items[touched];
                    if (t.Out == back) continue; // head on: both stop
                    // Into its back, or onto its side (9 Nov: side joins work; the items take turns with the ones already on it, see HandOver).
                    if (t.In == back || (Rules < RulesTakeOver && BeltJoins(n, back))) { q.NextType = BeltNext.Piece; q.NextSlot = touched; }   // 18: no side join between lines
                    continue;
                }
                if (buildingAt[n] > 0 && TakesOn(buildingAt[n] - 1, back) && DoorAt(buildingAt[n] - 1, n, back))
                {
                    int into = buildingAt[n] - 1;
                    q.NextType = BeltNext.Building; q.NextSlot = into;
                    ref Building b = ref Buildings.items[into];
                    b.BeltsIn++;
                    if (Tables.Buildings[b.Kind].Role == BuildingRole.Merge && b.InPieceCount < b.InPieces.Length) b.InPieces[b.InPieceCount++] = p;
                }
            }
            for (int f = 0; f < Splitters.High; f++)
            {
                if (!Splitters.IsAlive(f)) continue;
                ref Splitter sp = ref Splitters.items[f];
                sp.OutCount = 0; sp.IntoCount = 0;
                for (int s = 0; s < 4; s++)
                {
                    int n = Neighbour(sp.Cell, s);
                    if (n < 0) continue;
                    if (beltAt[n] > 0)
                    {
                        int touched = PieceTouching(n, Opposite(s));
                        ref readonly BeltPiece t = ref BeltPieces.items[touched];
                        if (t.In == Opposite(s) && t.Out != Opposite(s)) sp.Outs[sp.OutCount++] = touched;
                    }
                    else if (buildingAt[n] > 0 && TakesOn(buildingAt[n] - 1, Opposite(s)) && DoorAt(buildingAt[n] - 1, n, Opposite(s)))   // rules 150: its entry tile only
                    {
                        ref Building b = ref Buildings.items[buildingAt[n] - 1];
                        bool once = false;
                        for (int i = 0; i < sp.IntoCount; i++) once |= sp.Into[i] == buildingAt[n] - 1;
                        if (once) continue;
                        if (Tables.Buildings[b.Kind].Role == BuildingRole.Merge) { if (b.InForkCount < b.InForks.Length) b.InForks[b.InForkCount++] = f; }
                        else sp.Into[sp.IntoCount++] = buildingAt[n] - 1;
                        b.BeltsIn++;
                    }
                }
            }
            FillJunctionPush();
            for (int s = 0; s < Buildings.High; s++)
            {
                if (!Buildings.IsAlive(s) || !GivesOutput(Buildings.items[s].Kind)) continue;
                ref Building b = ref Buildings.items[s];
                FootTiles(b, out int x0, out int y0, out int x1, out int y1);
                for (int side = 0; side < 4; side++)
                {
                    if (!GivesOn(s, side)) continue;
                    for (int y = y0; y <= y1; y++)
                        for (int x = x0; x <= x1; x++)
                        {
                            int n = Neighbour(y * Grid.Width + x, side);
                            if (n < 0 || buildingAt[n] == s + 1 || b.OutWayCount >= b.OutWays.Length || !PortAt(s, y * Grid.Width + x, side, false)) continue;   // rules 150: its exit tile only
                            int back = Opposite(side);
                            if (forkAt[n] > 0) b.OutWays[b.OutWayCount++] = new OutWay { Kind = OutWayKind.Fork, Slot = forkAt[n] - 1 };
                            else if (beltAt[n] > 0)
                            {
                                int touched = PieceTouching(n, back);
                                ref readonly BeltPiece t = ref BeltPieces.items[touched];
                                if (!BuildingFeeds(n, back)) continue; // it runs into this side, passes by, or was drawn from open ground beside it
                                b.OutWays[b.OutWayCount++] = new OutWay { Kind = OutWayKind.BeltStart, Slot = touched };
                            }
                            else if (buildingAt[n] > 0 && TakesOn(buildingAt[n] - 1, back) && DoorAt(buildingAt[n] - 1, n, back) && !UnloadsInto(s, buildingAt[n] - 1) && !JunctionBounces(s, buildingAt[n] - 1, back) && !DoorKeepsFromJunction(s, buildingAt[n] - 1, side))
                            {
                                int into = buildingAt[n] - 1;
                                b.OutWays[b.OutWayCount++] = new OutWay { Kind = OutWayKind.Building, Slot = into };
                                ref Building t = ref Buildings.items[into];
                                t.BeltsIn++;
                                if (Tables.Buildings[t.Kind].Role == BuildingRole.Merge && t.InFromCount < t.InFrom.Length) t.InFrom[t.InFromCount++] = s;
                            }
                        }
                }
            }
            LinkForkChains();
        }
    }
}
