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
        /// <summary>"belt", "fork", or the building's kind name (arrow_tower, belt_merge...).</summary>
        public string OtherKind;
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
                    pieceLinks.Add(new PieceLink { OtherId = World.Splitters.IdOf(fork), OtherKind = "fork", Out = !otherFed, Side = (byte)side });
                    continue;
                }
                int o = World.OutOn(n, World.Opposite(side));
                if (o >= 0)
                {
                    int id = World.BeltPieces.IdOf(World.PieceTouching(n, World.Opposite(side)));
                    if (o == World.Opposite(side) || World.EndTurnsInto(cell, side)) pieceLinks.Add(new PieceLink { OtherId = id, OtherKind = "belt", Out = false, Side = (byte)side });
                    else if (side == replaced || World.BeltTakesFrom(n, World.Opposite(side))) pieceLinks.Add(new PieceLink { OtherId = id, OtherKind = "belt", Out = true, Side = (byte)side });
                    continue;
                }
                BuildingLink(n, side, true, true);
            }
            return pieceLinks;
        }

        /// <summary>The links a merge of this kind on this tile, turned by rotation, would make.</summary>
        IReadOnlyList<PieceLink> MergeLinks(int kind, Vec2 c, int rotation)
        {
            pieceLinks.Clear();
            if (World.CheckMergeOnBelt(kind, c, rotation, out int onBeltRot) == null) rotation = onBeltRot; // dropped on a belt it turns to fit
            int cell = World.Grid.CellOf(c);
            int ins = Sides.Rotate(World.InSidesOf(kind), rotation), outs = Sides.Rotate(World.OutSidesOf(kind), rotation);
            int replaced = World.TileOut(cell); // a belt tile it would take the place of leaves its road to the merge
            for (int side = 0; side < 4; side++)
            {
                bool isIn = (ins & (1 << side)) != 0, isOut = (outs & (1 << side)) != 0;
                int n = World.Neighbour(cell, side);
                if ((!isIn && !isOut) || n < 0) continue;
                int fork = World.ForkOn(n);
                if (fork >= 0) { pieceLinks.Add(new PieceLink { OtherId = World.Splitters.IdOf(fork), OtherKind = "fork", Out = isOut, Side = (byte)side }); continue; }
                int o = World.OutOn(n, World.Opposite(side));
                if (o >= 0)
                {
                    int id = World.BeltPieces.IdOf(World.PieceTouching(n, World.Opposite(side)));
                    if (isIn && (o == World.Opposite(side) || World.EndTurnsInto(cell, side))) pieceLinks.Add(new PieceLink { OtherId = id, OtherKind = "belt", Out = false, Side = (byte)side });
                    else if (isOut && (side == replaced || World.BeltTakesFrom(n, World.Opposite(side)))) pieceLinks.Add(new PieceLink { OtherId = id, OtherKind = "belt", Out = true, Side = (byte)side });
                    continue;
                }
                BuildingLink(n, side, isOut, isIn);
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
            if (World.Buildings.TryResolve(buildingId, out int s)) BeltLinksAt(World.Buildings.Items[s].Kind, World.Buildings.Items[s].Pos);
            return pieceLinks;
        }

        /// <summary>The belts that connect to a building of this kind standing at this snapped place.</summary>
        IReadOnlyList<PieceLink> BeltLinksAt(int kind, Vec2 at)
        {
            pieceLinks.Clear();
            var g = World.Grid;
            float half = Content.Tables.Buildings[kind].Size * 0.5f;
            bool takes = World.InSidesOf(kind) != 0, gives = World.OutSidesOf(kind) != 0;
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
                        int o = World.OutOn(n, back);
                        if (o < 0) continue;
                        int id = World.BeltPieces.IdOf(World.PieceTouching(n, back));
                        if (takes && (o == back || World.EndTurnsInto(cell, side))) pieceLinks.Add(new PieceLink { OtherId = id, OtherKind = "belt", Out = false, Side = (byte)side });
                        else if (gives && World.InSide(n, o) == back) pieceLinks.Add(new PieceLink { OtherId = id, OtherKind = "belt", Out = true, Side = (byte)side });
                    }
                }
            return pieceLinks;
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
