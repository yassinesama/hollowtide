#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    public sealed class HeroView
    {
        /// <summary>His unit id in State.Units (changes after each respawn).</summary>
        public int Id;
        public Vec2 Pos;
        public float Facing;
        public float Hp, MaxHp;
        public Weapon Weapon;
        /// <summary>The two columns on his back: item index (or -1) and count, each up to StackMax.</summary>
        public readonly int[] StackItems = { -1, -1 };
        public readonly int[] StackCounts = new int[2];
        /// <summary>The first column in use (kept for screens written for one column): item index or -1, and its count.</summary>
        public int StackItem;
        public int StackCount;
        /// <summary>How many items one column holds.</summary>
        public int StackMax;
        public HeroState State;
        /// <summary>Why he stopped what he was sent to do (HeroIdle), None while he works or was never sent.</summary>
        public HeroIdle Idle;
        /// <summary>12 Nov (world's tool in his hand): the node he is sent to gather, from the order on, before the first item; 0 when he is not gathering.</summary>
        public int TaskNode;
        public float RespawnIn;
        /// <summary>Seconds until a RecallHero puts him at the Hearthfire; 0 when not recalling.</summary>
        public float RecallIn;
        /// <summary>Healed this tick near the Hearthfire (11 Nov): show the green plus. Units: State.Units.Healing.</summary>
        public bool Healing;
        public float AuraRadius;
        public float RevealRadius;
        /// <summary>Where a walk order (HeroMove) will really stop him: the click itself, or the closest point he can reach to it. Valid while Walking toward it (HasMoveTarget).</summary>
        public Vec2 MoveTarget;
        public bool HasMoveTarget;
        /// <summary>He fired in the last half second, walking or not (in bow mode he shoots on the move): play the bow over the walk.</summary>
        public bool Shooting;
        /// <summary>Seconds since his last shot (a large number before the first).</summary>
        public float SinceLastShot;
    }
}
