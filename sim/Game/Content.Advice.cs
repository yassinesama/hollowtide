using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // Reads content/advice.json: the advice lines and when each fires.
    public sealed partial class GameContent
    {
        /// <summary>
        /// 19 Nov, rules 57 (content's advice rows): advice.json's rows with "when": "first_seen" (its id, and the enemy kind whose first showing
        /// fires it) and the row with "when": "full_moon". Read from content at every start, never saved.
        /// </summary>
        [NotSaved] public List<(string id, int enemy)> AdviceFirstSeen = new List<(string, int)>();
        [NotSaved] public string AdviceFullMoon;
        /// <summary>19 Nov night, rules 77 (content): the row with "when": "blood_moon", fired at a blood moon's dusk in place of the full_moon row.</summary>
        [NotSaved] public string AdviceBloodMoon;
        /// <summary>19 Nov night, rules 80 (content, design: before each night with a new kind the game says what to build): rows with "when": "night_coming", "night": N and an optional "map" (matched against the map's name, case aside), fired once early on day N, the day before night N.</summary>
        [NotSaved] public List<(string id, int night, string map)> AdviceNightComing = new List<(string, int, string)>();
        /// <summary>19 Nov night, rules 81: rows with "when": "dawn_hurt", "night": N, optional "map": fired at the dawn after night N if a wall, gate, tower or building is hurt or a ruin.</summary>
        [NotSaved] public List<(string id, int night, string map)> AdviceDawnHurt = new List<(string, int, string)>();

        /// <summary>19 Nov, rules 57: advice rows the sim fires from content.</summary>
        static void ReadAdvice(ContentSet c, GameContent g, GameTables t)
        {
            if (c.Advice?["advice"] is JArray adv)
                foreach (var row in adv)
                {
                    if (!(row is JObject ao) || !(J.S(ao, "id") is string aid)) continue;
                    string when = J.S(ao, "when");
                    if (when == "first_seen" && J.S(ao, "enemy") is string en && t.FindEnemy(en) >= 0) g.AdviceFirstSeen.Add((aid, t.FindEnemy(en)));
                    if (when == "full_moon") g.AdviceFullMoon = aid;
                    if (when == "blood_moon") g.AdviceBloodMoon = aid;
                    if (when == "night_coming" && J.I(ao, "night", 0) > 0) g.AdviceNightComing.Add((aid, J.I(ao, "night", 0), J.S(ao, "map")));
                    if (when == "dawn_hurt" && J.I(ao, "night", 0) > 0) g.AdviceDawnHurt.Add((aid, J.I(ao, "night", 0), J.S(ao, "map")));
                }
        }
    }
}
