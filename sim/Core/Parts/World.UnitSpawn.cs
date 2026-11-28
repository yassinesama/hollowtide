#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    public sealed partial class World
    {
        /// <summary>Puts one unit on the map now. Returns its id, or 0 when the store is full.</summary>
        public int SpawnUnit(int kind, Vec2 pos, Vec2 order, bool special = false)
        {
            var u = Units;
            if (!u.slots.TryAlloc(out int s, out int id)) return 0;
            var k = Tables.Units[kind];
            u.kind[s] = kind;
            u.x[s] = pos.x; u.y[s] = pos.y;
            u.hp[s] = k.Hp; u.maxHp[s] = k.Hp;
            u.facing[s] = 0;
            u.orderX[s] = order.x; u.orderY[s] = order.y;
            u.cooldown[s] = 0;
            u.lastShotTick[s] = -100000;
            u.holdFire[s] = false;
            u.speed[s] = k.Speed;
            u.range[s] = k.Range;
            u.shot[s] = RegisterShot(k.Shot);
            u.hitsAir[s] = k.HitsAir;
            u.rule[s] = (byte)TargetRule.ClosestToGoal;
            u.state[s] = (byte)UnitState.Idle;
            u.following[s] = false;
            u.special[s] = special;
            u.targetId[s] = 0;
            u.madeBy[s] = 0;
            u.invulnerable[s] = false;
            u.burnLeft[s] = 0; u.burnDps[s] = 0;
            u.focus[s] = 0; u.attackMove[s] = false; u.destX[s] = order.x; u.destY[s] = order.y;
            u.focusFirst[s] = FocusNone;
            u.aimId[s] = 0; u.moveX[s] = 0; u.moveY[s] = 0; u.stepFromX[s] = pos.x; u.stepFromY[s] = pos.y; u.idle[s] = IdleReason.None;
            return id;
        }

        /// <summary>Units that count against UnitCap (special ones do not).</summary>
        public int OrdinaryUnitCount
        {
            get
            {
                int n = 0;
                for (int s = 0; s < Units.High; s++) if (Units.IsAlive(s) && !Units.special[s] && !IsSoldier(Units.IdOf(s))) n++;
                return n;
            }
        }
    }
}
