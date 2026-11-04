using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>One link a fork or merge would make where it is being placed: the other end, which way items go, and on which side.</summary>
    public struct PieceLink
    {
        /// <summary>The building, fork or belt piece at the other end.</summary>
        public int OtherId;
        /// <summary>"belt", "fork", or the building's kind name (arrow_tower, belt_merge...).</summary>
        public string OtherKind;
        /// <summary>True when this piece feeds the other, false when the other feeds this piece.</summary>
        public bool Out;
        /// <summary>The side of this piece the link is on: 0 north, 1 east, 2 south, 3 west.</summary>
        public byte Side;
    }

    // Check(PlaceSplitter) and Check(PlaceBuilding belt_merge) tell the ghost the links the piece would make, so the screen lights them.
    public sealed partial class Sim
    {
        readonly List<PieceLink> pieceLinks = new List<PieceLink>();
        readonly List<Socket> linkScratch = new List<Socket>();

        static byte SideToward(Vec2 from, Vec2 to)
        {
            var d = to - from;
            return (byte)(Math.Abs(d.x) >= Math.Abs(d.y) ? (d.x >= 0 ? 1 : 3) : (d.y >= 0 ? 0 : 2));
        }

        /// <summary>The links a fork at p would make (p already snapped).</summary>
        IReadOnlyList<PieceLink> ForkLinks(Vec2 p)
        {
            pieceLinks.Clear();
            bool fed = false;
            BeltLinksAt(p, p, -1, ref fed);
            BuildingLinksAt(p, p, -1, ref fed);
            // Forks next to it on a line: a fork already fed feeds this one; otherwise this one (when fed) feeds it.
            var s = World.Splitters;
            for (int i = 0; i < s.High; i++)
            {
                if (!s.IsAlive(i)) continue;
                var d = s.Items[i].Pos - p;
                bool onLine = (Math.Abs(d.x) < 0.01f && Math.Abs(d.y) <= 2.05f) || (Math.Abs(d.y) < 0.01f && Math.Abs(d.x) <= 2.05f);
                if (!onLine || d.LengthSq < 0.25f) continue;
                bool otherFed = s.Items[i].Up != -1;
                pieceLinks.Add(new PieceLink { OtherId = s.IdOf(i), OtherKind = "fork", Out = !otherFed, Side = SideToward(p, s.Items[i].Pos) });
            }
            return pieceLinks;
        }

        /// <summary>The links a merge of this kind at centre c, turned by rotation, would make (both already snapped).</summary>
        IReadOnlyList<PieceLink> MergeLinks(int kind, Vec2 c, int rotation)
        {
            pieceLinks.Clear();
            var t = Content.Tables.Buildings[kind];
            // Dropped on a belt it cuts in: the sim's own turn and the belts there.
            if (World.CheckMergeOnBelt(kind, c, rotation, out int onBeltRot) == null) rotation = onBeltRot;
            int ins = Sides.Rotate(World.InSidesOf(kind), rotation), outs = Sides.Rotate(World.OutSidesOf(kind), rotation);
            float half = t.Size * 0.5f;
            for (int side = 0; side < 4; side++)
            {
                bool isIn = (ins & (1 << side)) != 0, isOut = (outs & (1 << side)) != 0;
                if (!isIn && !isOut) continue;
                var sock = World.SidePoint(c, half, side);
                int before = pieceLinks.Count;
                bool fed = false;
                BeltLinksAt(sock, c, side, ref fed);
                // A belt through the merge's point (it cuts in): the arriving half on a taking side, the leaving half on the giving side.
                BeltLinksAt(c, c, -1, ref fed, sock, side, isIn);
                BuildingLinksAt(sock, c, side, ref fed);
                var s = World.Splitters;
                for (int i = 0; i < s.High; i++)
                    if (s.IsAlive(i) && Vec2.DistSq(s.Items[i].Pos, sock) < World.ForkReach * World.ForkReach)
                        pieceLinks.Add(new PieceLink { OtherId = s.IdOf(i), OtherKind = "fork", Out = isOut, Side = (byte)side });
                // Keep only the links that fit the side: into a taking side, out of a giving side.
                for (int k = pieceLinks.Count - 1; k >= before; k--)
                    if ((pieceLinks[k].Out && !isOut) || (!pieceLinks[k].Out && !isIn)) pieceLinks.RemoveAt(k);
            }
            return pieceLinks;
        }

        /// <summary>Belts ending or starting at point (or, with onlySide, a belt through the centre seen from that side).</summary>
        void BeltLinksAt(Vec2 point, Vec2 centre, int side, ref bool fed, Vec2 sideSocket = default, int onlySide = -1, bool takingSide = false)
        {
            var b = World.BeltPieces;
            for (int i = 0; i < b.High; i++)
            {
                if (!b.IsAlive(i)) continue;
                var q = b.Items[i];
                if (onlySide >= 0)
                {
                    // Through the centre: the half on this side of it.
                    if (World.DistPointSegment(centre, q.From, q.To) > 0.05f) continue;
                    var dir = q.To - q.From;
                    bool arriving = Vec2.DistSq(q.To, centre) < 0.0025f || (Vec2.DistSq(q.From, centre) > 0.0025f && (sideSocket - centre).x * dir.x + (sideSocket - centre).y * dir.y < 0);
                    var far = arriving ? q.From : q.To;
                    if (SideToward(centre, far) != onlySide) continue;
                    pieceLinks.Add(new PieceLink { OtherId = b.IdOf(i), OtherKind = "belt", Out = !arriving, Side = (byte)onlySide });
                    continue;
                }
                if (Vec2.DistSq(q.To, point) < 0.0025f) { fed = true; pieceLinks.Add(new PieceLink { OtherId = b.IdOf(i), OtherKind = "belt", Out = false, Side = side >= 0 ? (byte)side : SideToward(point, q.From) }); }
                else if (Vec2.DistSq(q.From, point) < 0.0025f) pieceLinks.Add(new PieceLink { OtherId = b.IdOf(i), OtherKind = "belt", Out = true, Side = side >= 0 ? (byte)side : SideToward(point, q.To) });
                else if (side < 0 && World.DistPointSegment(point, q.From, q.To) < 0.05f)
                {
                    // A fork dropped on a belt's middle cuts it: fed from upstream, giving downstream.
                    fed = true;
                    pieceLinks.Add(new PieceLink { OtherId = b.IdOf(i), OtherKind = "belt", Out = false, Side = SideToward(point, q.From) });
                    pieceLinks.Add(new PieceLink { OtherId = b.IdOf(i), OtherKind = "belt", Out = true, Side = SideToward(point, q.To) });
                }
            }
        }

        /// <summary>Buildings whose taking or giving socket is at point.</summary>
        void BuildingLinksAt(Vec2 point, Vec2 centre, int side, ref bool fed)
        {
            var bs = World.Buildings;
            for (int i = 0; i < bs.High; i++)
            {
                if (!bs.IsAlive(i)) continue;
                World.SocketsOf(i, linkScratch);
                foreach (var so in linkScratch)
                {
                    if (Vec2.DistSq(so.Pos, point) > World.SocketTaken * World.SocketTaken) continue;
                    if (!so.In) fed = true;
                    pieceLinks.Add(new PieceLink { OtherId = bs.Items[i].Id, OtherKind = Content.Tables.Buildings[bs.Items[i].Kind].Name, Out = so.In, Side = side >= 0 ? (byte)side : SideToward(centre, bs.Items[i].Pos) });
                }
            }
        }
    }
}
