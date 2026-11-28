using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    public sealed partial class State
    {
        /// <summary>17 Nov: the stake traps (Trap: From and To its end tiles' centres, Tiles, Charges of TrapKind.Charges, BurnLeft over TrapKind.BurnSeconds, PushedBy).</summary>
        public StructStore<Trap> Traps => sim.World.Traps;
        /// <summary>17 Nov: the lever the hero is walking to or pulling (0 none).</summary>
        public int PullingLever => sim.PullingLever;
        public string TrapKindName(int i) => i >= 0 && i < t.Traps.Count ? t.Traps[i].Name : null;
        public TrapKind TrapKindOf(int i) => i >= 0 && i < t.Traps.Count ? t.Traps[i] : null;
        /// <summary>18 Nov: where trap id's stakes point, 0 north, 1 east, 2 south, 3 west (only the look).</summary>
        public int TrapFacing(int id) => sim.World.TrapFacing(id);
    }
}
