#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>One thing on fire this tick (a dragon's breath, a burning walker's touch). Thing: 0 wall piece, 1 building, 2 belt tile, 3 unit.</summary>
    public struct BurningView
    {
        public int Id;
        public byte Thing;
        public Vec2 Pos;
        /// <summary>Half its width in metres: half a tile for a wall piece or belt tile, the footprint's half for a building.</summary>
        public float HalfWidth;
        public float SecondsLeft, DamagePerSecond;
    }

    public sealed partial class State
    {
        /// <summary>Every wall piece, building and belt tile on fire now, refreshed each tick. Reused: copy to keep.</summary>
        public IReadOnlyList<BurningView> Burning => burning;

        readonly List<BurningView> burning = new List<BurningView>(256);

        void RefreshBurning()
        {
            burning.Clear();
            var w = sim.World;
            for (int i = 0; i < w.Walls.High; i++)
            {
                if (!w.Walls.IsAlive(i)) continue;
                ref readonly Wall x = ref w.Walls.items[i];
                if (x.BurnLeft > 0) burning.Add(new BurningView { Id = x.Id, Thing = 0, Pos = (x.From + x.To) * 0.5f, HalfWidth = w.Grid.CellSize * 0.5f, SecondsLeft = x.BurnLeft, DamagePerSecond = x.BurnDps });
            }
            for (int i = 0; i < w.Buildings.High; i++)
            {
                if (!w.Buildings.IsAlive(i)) continue;
                ref readonly Building x = ref w.Buildings.items[i];
                if (x.BurnLeft > 0 && !x.Wrecked) burning.Add(new BurningView { Id = x.Id, Thing = 1, Pos = x.Pos, HalfWidth = w.FootRadius(x), SecondsLeft = x.BurnLeft, DamagePerSecond = x.BurnDps });
            }
            for (int i = 0; i < w.BeltPieces.High; i++)
            {
                if (!w.BeltPieces.IsAlive(i)) continue;
                ref readonly BeltPiece x = ref w.BeltPieces.items[i];
                if (x.BurnLeft > 0) burning.Add(new BurningView { Id = x.Id, Thing = 2, Pos = x.Pos, HalfWidth = w.Grid.CellSize * 0.5f, SecondsLeft = x.BurnLeft, DamagePerSecond = x.BurnDps });
            }
            var u = w.Units;
            for (int i = 0; i < u.High; i++)
                if (u.IsAlive(i) && u.burnLeft[i] > 0) burning.Add(new BurningView { Id = u.IdOf(i), Thing = 3, Pos = new Vec2(u.x[i], u.y[i]), HalfWidth = 0.5f, SecondsLeft = u.burnLeft[i], DamagePerSecond = u.burnDps[i] });
        }
    }
}
