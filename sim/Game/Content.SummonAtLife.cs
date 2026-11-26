#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>
    /// The row words of a summoner: "summons" (by the clock, "summonEverySeconds"), from rules 139 "summonsAtLife" (by its life) and
    /// "summonsWhenIdle" (small ones while no blow of its own is ready), and "raisable" on a boss. EnemyKind.SummonAtLife.cs says what each does.
    /// </summary>
    public sealed partial class GameContent
    {
        /// <summary>
        /// One list of summons entries: each a plain name (comes out as a wave one would) or {"enemy", "life", "damage", "speed"} with all three
        /// written (a missing one is a load error). An entry outside the run's ring is left out.
        /// </summary>
        static void ReadSummonList(ContentSet c, GameTables t, JArray list, string row, List<int> kinds, List<float> life, List<float> damage, List<float> speed, List<float>? share = null, float atLife = 0f)
        {
            foreach (var entry in list)
            {
                var one = entry as JObject;
                string sn = one != null ? J.S(one, "enemy") ?? "" : (string?)entry ?? "";
                if (c.Enemies[sn] == null) throw new ContentException($"{row}: summons names an unknown enemy {sn}");
                int sk = t.FindEnemy(sn);
                if (sk < 0) continue;
                kinds.Add(sk);
                string where = $"{row} summons {sn}";
                life.Add(one != null ? Need(one, "life", where) : 1f); damage.Add(one != null ? Need(one, "damage", where) : 1f); speed.Add(one != null ? Need(one, "speed", where) : 1f);
                share?.Add(atLife);
            }
        }

        /// <summary>Rules 139: "summonsAtLife", "summonsWhenIdle" and "raisable" on an enemy row.</summary>
        static void LinkSummonAtLife(ContentSet c, GameTables t, int ki, JToken value, string row)
        {
            var k = t.Enemies[ki];
            k.Raisable = value["raisable"] is JValue rv && (bool)rv;
            if (value["summonsAtLife"] is JArray steps)
            {
                if (value["summons"] != null || value["summonEverySeconds"] != null) throw new ContentException($"{row}: \"summonsAtLife\" and \"summons\" (by the clock) cannot both be written");
                var kinds = new List<int>(); var life = new List<float>(); var damage = new List<float>(); var speed = new List<float>(); var share = new List<float>();
                float last = 1f;
                foreach (var step in steps)
                {
                    var s = step as JObject ?? throw new ContentException($"{row} summonsAtLife: each step is {{\"lifeBelow\", \"summons\"}}");
                    float below = Need(s, "lifeBelow", row + " summonsAtLife");
                    if (below <= 0f || below >= last) throw new ContentException($"{row} summonsAtLife: lifeBelow {below} must be above 0 and under the step before ({last}), highest first");
                    last = below;
                    if (!(s["summons"] is JArray list)) throw new ContentException($"{row} summonsAtLife lifeBelow {below}: \"summons\" is missing");
                    ReadSummonList(c, t, list, row, kinds, life, damage, speed, share, below);
                }
                k.Summons = kinds.ToArray(); k.SummonLife = life.ToArray(); k.SummonDamage = damage.ToArray(); k.SummonSpeed = speed.ToArray();
                k.SummonAtLife = share.ToArray();
            }
            if (value["summonsWhenIdle"] is JObject idle)
            {
                string where = row + " summonsWhenIdle";
                k.IdleSummonEverySeconds = Need(idle, "everySeconds", where);
                if (k.IdleSummonEverySeconds <= 0f) throw new ContentException($"{where}: everySeconds must be above 0");
                if (!(idle["summons"] is JArray list)) throw new ContentException($"{where}: \"summons\" is missing");
                var kinds = new List<int>(); var life = new List<float>(); var damage = new List<float>(); var speed = new List<float>();
                ReadSummonList(c, t, list, row, kinds, life, damage, speed);
                k.IdleSummons = kinds.ToArray(); k.IdleLife = life.ToArray(); k.IdleDamage = damage.ToArray(); k.IdleSpeed = speed.ToArray();
            }
        }
    }
}
