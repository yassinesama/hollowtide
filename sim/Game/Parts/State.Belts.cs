#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    public sealed partial class State
    {
        /// <summary>How fast belts run now: the belt's own speed, and the season's scale on it.</summary>
        public float BeltSpeed => t.Belt.Speed;
        public float BeltSpeedScale => sim.World.BeltSpeedScale;
        public StructStore<BeltPiece> Belts => sim.World.BeltPieces;
        /// <summary>Every item on every belt. Position on the map: State.BeltItemPosition(slot).</summary>
        public BeltItemStore BeltItems => sim.World.BeltItems;
        public StructStore<Splitter> Splitters => sim.World.Splitters;
        /// <summary>Where item i crossing a fork is now (0 to CrossCount; Crossing[i].Item is what it is).</summary>
        public Vec2 ForkItemPos(in Splitter f, int i) => Hollowtide.Core.World.CrossPoint(f.Crossing[i], f.Pos);
        /// <summary>Where item i crossing a merge is now.</summary>
        public Vec2 MergeItemPos(in Building m, int i) => Hollowtide.Core.World.CrossPoint(m.Crossing[i], m.Pos);

        /// <summary>Stretches of belt the enemies destroyed. Offer PlaceBelt([gap.From, gap.To]) to lay just that piece again.</summary>
        public IReadOnlyList<BeltGap> BeltGaps => sim.World.BeltGaps;

        public Vec2 BeltItemPosition(int slot) => sim.World.BeltItemPosition(slot);
    }
}
