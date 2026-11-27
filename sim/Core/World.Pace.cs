#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    // 22 Nov, rules 96 (board hollowtide/runner-escort, Yassine: "the runners should be part with the tank and ox, not running in front always ...
    // the runner's speed of the group with the tank or boss should adapt to their speed. But once it attacks, it should run wild ... once we are
    // close to the base"): a wave row that follows a kind and writes a break-off distance keeps pace with one of that kind. It walks no faster
    // than its pace setter and never ahead of it, until it comes within the break-off distance of the base, it or its pace setter attacks, or
    // its pace setter dies; from then on it goes at its own speed for good. (Yassine, the same day: "the rush runner wave could even be after
    // you've already sent the ox etc, so it destroys the defenses first and then the runners' rush arrives".) One that waits for the kind it
    // follows (WaitsForIt) stands where it came out until one of that kind attacks or dies, then rushes at its own speed.
    public sealed partial class World
    {
        /// <summary>Rules 96: by enemy id, the distance from the base (metres) at which it stops keeping pace with the kind it follows; WaitsForIt: it waits instead.</summary>
        [SaveAdded(28)] Dictionary<int, float>? paceBreak;
        /// <summary>Rules 96: by enemy id, the id of the one it keeps pace with, once chosen.</summary>
        [SaveAdded(28)] Dictionary<int, int>? paceWith;
        /// <summary>How far ahead of its pace setter (nearer the base) one keeping pace may walk before it waits, in metres.</summary>
        const float PaceLead = 2f;
        /// <summary>For Paces: it does not walk with the kind it follows but waits until one of them attacks.</summary>
        public const float WaitsForIt = -1f;

        /// <summary>This enemy, which follows a kind (Follows), keeps pace with one of that kind until it is breakOff metres from the base, or with WaitsForIt waits for one to attack.</summary>
        public void Paces(int enemyId, float breakOff)
        {
            if (Rules < RulesPace || (breakOff <= 0f && breakOff != WaitsForIt) || followOf == null || !followOf.ContainsKey(enemyId)) return;
            (paceBreak ??= new Dictionary<int, float>())[enemyId] = breakOff;
        }

        /// <summary>True while this enemy keeps pace with another (for the tests and the picture).</summary>
        public bool KeepsPace(int enemyId) => paceBreak != null && paceBreak.ContainsKey(enemyId);

        /// <summary>
        /// Rules 96, part of an enemy's walk: one keeping pace walks no faster than its pace setter, and waits when it is ahead of it or the
        /// setter has not come out yet. speed: its own, lowered here. True: it waits this tick.
        /// </summary>
        bool PaceHolds(int s, Vec2 pos, ref float speed)
        {
            var e = Enemies;
            int id = e.IdOf(s);
            if (paceBreak == null || !paceBreak.TryGetValue(id, out float breakOff)) return false;
            bool waits = breakOff == WaitsForIt;
            if (followOf == null || !followOf.TryGetValue(id, out int kind) || e.state[s] == (byte)EnemyState.Attacking || (!waits && Vec2.Dist(pos, GoalPos) <= breakOff)) { BreakOff(id); return false; }
            int ts = -1;
            if (paceWith != null && paceWith.TryGetValue(id, out int tid))
            {
                if (!e.TryResolve(tid, out ts) || e.hp[ts] <= 0) { BreakOff(id); return false; }   // its pace setter died: its own speed from here
            }
            else
            {
                ts = NearestAlive(kind, pos);
                if (ts < 0)
                {
                    if (SetterComing(kind, e.tag[s])) return true;   // its setter is still to come out of the same portal: it waits for it
                    BreakOff(id); return false;
                }
                (paceWith ??= new Dictionary<int, int>())[id] = e.IdOf(ts);
            }
            if (e.state[ts] == (byte)EnemyState.Attacking) { BreakOff(id); return false; }   // the group attacks: it runs wild
            if (waits) return true;   // the big ones go first
            var at = new Vec2(e.x[ts], e.y[ts]);
            if (Vec2.Dist(pos, GoalPos) < Vec2.Dist(at, GoalPos) - PaceLead) return true;   // ahead of its setter: it waits
            float setterSpeed = WalkSpeed(ts);
            speed = Math.Min(speed, setterSpeed);
            return false;
        }

        /// <summary>The slot of the living enemy of this kind nearest pos, -1 none (an escort's thrower, a pace setter).</summary>
        int NearestAlive(int kind, Vec2 pos)
        {
            var e = Enemies;
            int found = -1;
            float best = float.MaxValue;
            for (int o = 0; o < e.High; o++)
            {
                if (!e.IsAlive(o) || e.hp[o] <= 0 || e.kind[o] != kind) continue;
                float d = Vec2.DistSq(pos, new Vec2(e.x[o], e.y[o]));
                if (d < best) { best = d; found = o; }
            }
            return found;
        }

        /// <summary>A spawn job of this kind with this tag still has some to send.</summary>
        bool SetterComing(int kind, int tag)
        {
            for (int j = 0; j < jobCount; j++) if (jobLeft[j] > 0 && jobKind[j] == kind && jobTag[j] == tag) return true;
            return false;
        }

        void BreakOff(int id) { paceBreak?.Remove(id); paceWith?.Remove(id); if (Rules >= RulesRushOut) (brokeOff ??= new HashSet<int>()).Add(id); }

        /// <summary>
        /// 27 Nov, rules 143 (FTT-327; FTT-294 made the shield giant's dome 8 tiles round): one that broke off its pace runs wild, so a dome no
        /// longer keeps it. Before, a runner under its pace setter's dome stayed in it until the holder was two tiles behind it on its road;
        /// with a dome that wide it never got there (a step past the rim is refused) and it walked in with the giant instead of rushing.
        /// </summary>
        public const int RulesRushOut = 143;
        /// <summary>Rules 143: by enemy id, those that kept pace and broke off; a dome neither takes nor keeps them.</summary>
        [SaveAdded(43)] HashSet<int>? brokeOff;
        /// <summary>Rules 143: this enemy kept pace with another and broke off, so it runs wild (out of any dome).</summary>
        public bool BrokeOff(int enemyId) => brokeOff != null && brokeOff.Contains(enemyId);

        /// <summary>
        /// 27 Nov, rules 144 (FTT-325, his words on the shield giant: "they must not walk right next to each other but spread to cover the most
        /// ground"): a kind with KeepApart (its row's "keepApartTiles") keeps that far from the others of its kind on its way in, so their domes
        /// overlap little. One that has another of its kind ahead of it (nearer the base; the older one on a tie) and closer than KeepApart waits
        /// this tick. Not while it attacks, and not behind one that attacks: at the walls they come together again.
        /// </summary>
        public const int RulesKeepApart = 144;

        bool KeepsApart(int s, EnemyKind k, Vec2 pos)
        {
            var e = Enemies;
            if (e.state[s] == (byte)EnemyState.Attacking) return false;
            float mine = Vec2.Dist(pos, GoalPos), apartSq = k.KeepApart * k.KeepApart;
            int kind = e.kind[s], id = e.IdOf(s);
            for (int o = 0; o < e.High; o++)
            {
                if (o == s || !e.IsAlive(o) || e.hp[o] <= 0 || e.kind[o] != kind || e.state[o] == (byte)EnemyState.Attacking) continue;
                var at = new Vec2(e.x[o], e.y[o]);
                if (Vec2.DistSq(pos, at) >= apartSq) continue;
                float theirs = Vec2.Dist(at, GoalPos);
                if (theirs < mine || (theirs == mine && e.IdOf(o) < id)) return true;
            }
            return false;
        }
    }
}
