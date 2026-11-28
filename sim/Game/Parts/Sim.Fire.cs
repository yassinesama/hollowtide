#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    public sealed partial class Sim
    {
        // ----- Hearthfire -----

        /// <summary>11 Nov: the hero and the units within HealRadius of the core heal a little every tick; Units.Healing says who was.</summary>
        void HealNearCore()
        {
            var u = World.Units;
            float r2 = Content.HealRadius * Content.HealRadius, dt = SimTime.Dt;
            var core = Map.Hearthfire;
            for (int s = 0; s < u.High; s++)
            {
                u.healing[s] = false;
                if (!u.IsAlive(s) || u.hp[s] <= 0 || u.hp[s] >= u.maxHp[s]) continue;
                float dx = u.x[s] - core.x, dy = u.y[s] - core.y;
                if (dx * dx + dy * dy > r2) continue;
                if (!World.Reaches(core, new Vec2(u.x[s], u.y[s]), ReachWay.Floor)) continue; // 11 Nov night: the fire's warmth stays on its own floor
                float rate = u.IdOf(s) == heroUnitId ? Content.HeroHealPerSecond : Content.UnitHealPerSecond;
                if (rate <= 0) continue;
                u.hp[s] = Math.Min(u.maxHp[s], u.hp[s] + rate * dt);
                u.healing[s] = true;
            }
        }

        /// <summary>The current level's heal by day: each level writes its own "healPerSecondByDay" (its one home, 25 Nov); no level, no heal.</summary>
        internal float HealPerSecondByDay
        {
            get
            {
                var levels = Content.HearthfireLevels;
                if (hearthfireLevel >= 1 && hearthfireLevel <= levels.Count) return levels[hearthfireLevel - 1].HealPerSecondByDay;
                return 0;
            }
        }

        void HearthfireAfterStep()
        {
            ref Building hf = ref World.GoalRef;
            // 12 Nov: the fire goes out before the day heals it. Healed first, a fire brought to 0 by day (a straggler after dawn, a day raid)
            // was back above 0 before this check and the run never ended.
            if (lit && hf.Hp <= 0 && !fireImmortal && nightTrials && phase == Phase.Night && !waitingRetry)
            {
                // 16 Nov, night trials: a defeat gives the night's result and waits for RetryNight; the game is not over.
                NightEnds(lost: true);
                World.ClearSpawnJobs();
                waitingRetry = true;
                return;
            }
            if (lit && hf.Hp <= 0 && !fireImmortal && !waitingRetry)
            {
                lit = false;
                events.Add((int)EventType.HearthfireOut, hearthfireId, 0, 0, 0, hf.Pos);
                End(Outcome.Lost);
                return;
            }
            if (phase == Phase.Day && lit && hf.Hp < hf.MaxHp)
                hf.Hp = Math.Min(hf.MaxHp, hf.Hp + HealPerSecondByDay * SimTime.Dt);
        }

        /// <summary>The levels carry bills: growing pays the whole bill from the pile at once. Content with none spends wood alone.</summary>
        bool CoreHasBills
        {
            get
            {
                foreach (var l in Content.HearthfireLevels) if (l.ToNext.Count > 0) return true;
                return false;
            }
        }

        /// <summary>What the next level costs, one line per item; empty at the top.</summary>
        internal IReadOnlyList<(int item, int count)> CoreBill => Content.HearthfireLevels[Math.Min(hearthfireLevel, Content.HearthfireLevels.Count) - 1].ToNext;

        /// <summary>Sets the core's level from outside the bills (the admin panel, tests).</summary>
        internal void SetCoreLevel(int level)
        {
            hearthfireLevel = Math.Max(1, Math.Min(level, Content.HearthfireLevels.Count));
            ApplyHearthfireLevel(silent: false);
        }

        /// <summary>This core level or above is reached.</summary>
        internal bool LevelReached(int level) => hearthfireLevel >= level;

        /// <summary>Wood the next level asks for from the pile, or 0 at the top level.</summary>
        internal int WoodToNextLevel => hearthfireLevel < Content.HearthfireLevels.Count ? Content.HearthfireLevels[hearthfireLevel].WoodToReach : 0;

        void ApplyHearthfireLevel(bool silent)
        {
            var l = Content.HearthfireLevels[Math.Min(hearthfireLevel, Content.HearthfireLevels.Count) - 1];
            World.UnitCap = l.UnitCap;
            World.UnlockLevel = hearthfireLevel;
            if (!silent) events.Add((int)EventType.HearthfireLevel, hearthfireId, 0, hearthfireLevel, 0, Map.Hearthfire);
        }

        internal int UnitCap => World.UnitCap;
        internal float HearthfireRevealRadius => Guided ? tutorial.SightRadius : Math.Max(Map.StartRevealRadius, Content.HearthfireLevels[Math.Min(hearthfireLevel, Content.HearthfireLevels.Count) - 1].RevealRadius);
    }
}
