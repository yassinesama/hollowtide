using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 19 Nov night, rules 86 (his pick, the Bone Clogger: "it throws skulls onto the belts as junk that blocks the cargo; a filter turns them
    // aside"). An enemy with throwsJunk puts its item on the nearest belt in reach with room, every so many seconds. No building takes junk, so it
    // stops its line at the first taker; a filter set to it turns it onto a spur, and at a belt's open end it falls off.
    public sealed partial class GameHooks
    {
        /// <summary>Seconds to each thrower's next throw, by enemy id.</summary>
        [SaveAdded(26)] Dictionary<int, float> junkIn;

        public bool IsJunk(World w, int item)
        {
            var junk = (w.Tables as GameTables)?.ItemJunk;
            return junk != null && item >= 0 && item < junk.Length && junk[item] && w.Rules >= GameRules.RulesJunk;
        }

        public override bool NothingTakes(World w, int item) => IsJunk(w, item);

        public override void FellOffBelt(World w, int beltPieceId, int item, Vec2 pos, EventBuffer events) => events.Add((int)EventType.JunkDropped, beltPieceId, item, 0, 0, pos);

        void ThrowJunk(World w, int s, GameEnemyKind k, Vec2 pos, EventBuffer events)
        {
            junkIn ??= new Dictionary<int, float>();
            int id = w.Enemies.IdOf(s);
            if (!junkIn.TryGetValue(id, out float left)) left = Math.Min(2f, k.JunkEverySeconds);   // its first throw soon after it comes in reach
            left -= SimTime.Dt;
            if (left > 0) { junkIn[id] = left; return; }
            int thrown = 0;
            for (int n = 0; n < k.JunkCount; n++)
            {
                int best = -1; float bestD = k.JunkRange * k.JunkRange;
                for (int p = 0; p < w.BeltPieces.High; p++)
                {
                    if (!w.BeltPieces.IsAlive(p)) continue;
                    ref readonly BeltPiece bp = ref w.BeltPieces.items[p];
                    if (bp.Rising || bp.Bridge) continue;
                    float d = Vec2.DistSq(bp.Pos, pos);
                    if (d > bestD || !w.CanAppend(p, w.Tables.Belt.Spacing)) continue;
                    best = p; bestD = d;
                }
                if (best < 0 || !w.AppendItem(best, k.JunkItem, 0f)) break;
                thrown++;
                events.Add((int)EventType.JunkThrown, id, k.JunkItem, w.BeltPieces.IdOf(best), 0, w.BeltPieces.items[best].Pos);
            }
            junkIn[id] = thrown > 0 ? k.JunkEverySeconds : 1f;   // nothing in reach: look again in a second
        }
    }
}
