using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>One link of a fork, merge or building, standing or being placed: the other end, which way items go, and on which side.</summary>
    public struct PieceLink
    {
        /// <summary>The building, fork or belt tile at the other end.</summary>
        public int OtherId;
        /// <summary>BeltKind, ForkKind, or the building's kind name (arrow_tower, belt_junction...); BuildingKind when that name is not known.</summary>
        public string OtherKind;
        /// <summary>The words OtherKind uses for a belt tile, a fork and a building of unknown kind: readers outside the rules compare with these, never with a typed word.</summary>
        public const string BeltKind = "belt", ForkKind = "fork", BuildingKind = "building";
        /// <summary>True when this piece feeds the other, false when the other feeds this piece.</summary>
        public bool Out;
        /// <summary>The side of this piece the link is on: 0 north, 1 east, 2 south, 3 west.</summary>
        public byte Side;
    }

    // Check(PlaceSplitter) and Check(PlaceBuilding) tell the ghost the links the piece would make, so the screen lights them. BuildingLinks
    // tells the same of a building that stands.
    public sealed partial class Sim
    {
        readonly List<PieceLink> pieceLinks = new List<PieceLink>();
        readonly List<(int side, int otherId, bool output)> mergeLinks = new List<(int, int, bool)>();

        /// <summary>The links a fork on this tile would make. Every side is open: what touches it decides.</summary>
        IReadOnlyList<PieceLink> ForkLinks(Vec2 p)
        {
            pieceLinks.Clear();
            int cell = World.Grid.CellOf(p);
            int replaced = World.TileOut(cell); // a belt tile it would take the place of leaves its road to the fork
            for (int side = 0; side < 4; side++)
            {
                int n = World.Neighbour(cell, side);
                if (n < 0) continue;
                int fork = World.ForkOn(n);
                if (fork >= 0)
                {
                    bool otherFed = World.Splitters.Items[fork].Up != -1;
                    pieceLinks.Add(new PieceLink { OtherId = World.Splitters.IdOf(fork), OtherKind = PieceLink.ForkKind, Out = !otherFed, Side = (byte)side });
                    continue;
                }
                int o = World.OutOn(n, World.Opposite(side));
                if (o >= 0)
                {
                    int id = World.BeltPieces.IdOf(World.PieceTouching(n, World.Opposite(side)));
                    if (o == World.Opposite(side) || World.EndTurnsInto(cell, side)) pieceLinks.Add(new PieceLink { OtherId = id, OtherKind = PieceLink.BeltKind, Out = false, Side = (byte)side });
                    else if (side == replaced || World.BeltTakesFrom(n, World.Opposite(side))) pieceLinks.Add(new PieceLink { OtherId = id, OtherKind = PieceLink.BeltKind, Out = true, Side = (byte)side });
                    continue;
                }
                BuildingLink(n, side, true, true);
            }
            return pieceLinks;
        }

        /// <summary>
        /// The belts connected to a standing building, for the hover's arrows: Out true for a belt taking items away, false for one bringing
        /// them in. A belt alongside is not listed. Empty for an unknown id. Reused: copy to keep.
        /// </summary>
        public IReadOnlyList<PieceLink> BuildingLinks(int buildingId)
        {
            pieceLinks.Clear();
            if (!World.Buildings.TryResolve(buildingId, out int s)) return pieceLinks;
            if (Content.Tables.Buildings[World.Buildings.Items[s].Kind].Role == BuildingRole.Merge)
            {
                // 14 Nov evening (router review C6): a standing router's arrows are its links as items really move (World.MergeLinks), not worked out again.
                World.MergeLinks(s, mergeLinks);
                foreach (var (side, other, output) in mergeLinks)
                {
                    int k = Ids.Kind(other);
                    string kind = k == Ids.KindBelt ? PieceLink.BeltKind : k == Ids.KindSplitter ? PieceLink.ForkKind : World.Buildings.TryResolve(other, out int os) ? Content.Tables.Buildings[World.Buildings.Items[os].Kind].Name : PieceLink.BuildingKind;
                    pieceLinks.Add(new PieceLink { OtherId = other, OtherKind = kind, Out = output, Side = (byte)side });
                }
                return pieceLinks;
            }
            BeltLinksAt(World.Buildings.Items[s].Kind, World.Buildings.Items[s].Pos, World.Buildings.Items[s].Rotation);
            return pieceLinks;
        }

        /// <summary>The belts that connect to a building of this kind standing at this snapped place.</summary>
        IReadOnlyList<PieceLink> BeltLinksAt(int kind, Vec2 at, int rotation, bool looseEndsJoin = false)
        {
            pieceLinks.Clear();
            var g = World.Grid;
            float half = Content.Tables.Buildings[kind].Size * 0.5f;
            // 13 Nov evening (his crystal kiln at rotation 180: the belt drawn out of its south side was listed as its way out, the blue arrow,
            // while the kiln gives only north: "Idle: no way out"): a link is listed on a side only when the building takes or gives on that
            // side after its rotation, as the game moves items.
            int inBits = World.TakesInput(kind) ? Sides.Rotate(World.InSidesOf(kind), rotation) : 0;
            int outBits = World.GivesOutput(kind) ? Sides.Rotate(World.OutSidesOf(kind), rotation) : 0;
            bool junction = Content.Tables.Buildings[kind].Role == BuildingRole.Merge;
            int x0 = g.CellX(at.x - half + 0.01f), x1 = g.CellX(at.x + half - 0.01f), y0 = g.CellY(at.y - half + 0.01f), y1 = g.CellY(at.y + half - 0.01f);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int cell = y * g.Width + x;
                    for (int side = 0; side < 4; side++)
                    {
                        int n = World.Neighbour(cell, side), back = World.Opposite(side);
                        if (n < 0) continue;
                        int nx = n % g.Width, ny = n / g.Width;
                        if (nx >= x0 && nx <= x1 && ny >= y0 && ny <= y1) continue;
                        // 13 Nov evening: a loose belt end beside a junction joins it (World.LooseEndJoin, the same rule the build applies).
                        int loose = junction && looseEndsJoin ? World.LooseEndJoin(cell, side) : 0;
                        if (loose != 0) { pieceLinks.Add(new PieceLink { OtherId = World.BeltPieces.IdOf(World.PieceTouching(n, back)), OtherKind = PieceLink.BeltKind, Out = loose >= 2, Side = (byte)side }); continue; }
                        int o = World.OutOn(n, back);
                        if (o < 0) { if (junction) JunctionBuildingLink(n, side); continue; }
                        int id = World.BeltPieces.IdOf(World.PieceTouching(n, back));
                        bool takes = (inBits & (1 << side)) != 0, gives = (outBits & (1 << side)) != 0;
                        if (takes && (o == back || World.EndTurnsInto(cell, side))) pieceLinks.Add(new PieceLink { OtherId = id, OtherKind = PieceLink.BeltKind, Out = false, Side = (byte)side });
                        else if (gives && (World.BuildingOn(cell) >= 0 ? World.BuildingFeeds(n, back) : World.InSide(n, o) == back || World.BeltTakesFrom(n, back))) pieceLinks.Add(new PieceLink { OtherId = id, OtherKind = PieceLink.BeltKind, Out = true, Side = (byte)side });
                    }
                }
            return pieceLinks;
        }

        /// <summary>
        /// A building touching a junction with no belt between: the junction takes from one that gives and gives into one that only takes
        /// (World.JunctionBounces). Two junctions touching do not link.
        /// </summary>
        void JunctionBuildingLink(int n, int side)
        {
            int b = World.BuildingOn(n);
            if (b < 0 || Content.Tables.Buildings[World.Buildings.Items[b].Kind].Role == BuildingRole.Merge) return;
            int back = World.Opposite(side), id = World.Buildings.IdOf(b);
            if (World.GivesOn(b, back)) pieceLinks.Add(new PieceLink { OtherId = id, OtherKind = PieceLink.BuildingKind, Out = false, Side = (byte)side });
            else if (World.TakesOn(b, back)) pieceLinks.Add(new PieceLink { OtherId = id, OtherKind = PieceLink.BuildingKind, Out = true, Side = (byte)side });
        }

        void BuildingLink(int n, int side, bool mayFeed, bool mayTake)
        {
            int b = World.BuildingOn(n);
            if (b < 0) return;
            var k = Content.Tables.Buildings[World.Buildings.Items[b].Kind].Name;
            if (mayFeed && World.TakesOn(b, World.Opposite(side))) pieceLinks.Add(new PieceLink { OtherId = World.Buildings.IdOf(b), OtherKind = k, Out = true, Side = (byte)side });
            if (mayTake && World.GivesOn(b, World.Opposite(side))) pieceLinks.Add(new PieceLink { OtherId = World.Buildings.IdOf(b), OtherKind = k, Out = false, Side = (byte)side });
        }
    }
}
