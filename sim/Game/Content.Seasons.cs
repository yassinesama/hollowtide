using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // Reads content/seasons.json: the calendar.
    public sealed partial class GameContent
    {
        public CalendarConfig Calendar = new CalendarConfig();

        /// <summary>seasons.json: the lengths of day, dusk and night, and each season.</summary>
        static void ReadSeasons(ContentSet c, GameContent g)
        {
            var s = c.Seasons;
            g.Calendar = new CalendarConfig
            {
                DaySeconds = Need(s, "daySeconds", "seasons.json"), DuskSeconds = Need(s, "duskSeconds", "seasons.json"), NightSeconds = Need(s, "nightSeconds", "seasons.json"),
                NightsPerSeason = J.I(s, "nightsPerSeason", 3),
            };
            // 23 Nov, rules 108: each day's own length, and what comes past the list
            if (s["daySecondsByNight"] is JArray byNight) foreach (var d in byNight) g.Calendar.DaySecondsByNight.Add((float)d);
            string after = J.S(s, "daySecondsAfterList") ?? "repeat";
            if (after != "repeat" && after != "last") throw new ContentException($"seasons.json: daySecondsAfterList \"{after}\" (repeat or last)");
            g.Calendar.DaySecondsRepeat = after == "repeat";
            var seasonsObj = s["seasons"] as JObject ?? new JObject();
            var order = new List<string>();
            if (s["order"] is JArray ord) foreach (var o in ord) order.Add((string)o);
            else foreach (var p in seasonsObj.Properties()) order.Add(p.Name);
            foreach (var name in order)
            {
                var so = seasonsObj[name] as JObject ?? throw new ContentException("season " + name + " is listed in order but missing");
                g.Calendar.Seasons.Add(new SeasonConfig
                {
                    Name = name, DayScale = J.F(so, "dayScale", 1), NightScale = J.F(so, "nightScale", 1), UnitSpeedScale = J.F(so, "unitSpeedScale", 1),
                    WoodsRegrow = J.B(so, "woodsRegrow", false), WoodsRegrowPerMinute = J.F(so, "woodsRegrowPerMinute", 0), LakesFrozen = J.B(so, "lakesFrozen", false), BeltSpeedScale = J.F(so, "beltSpeedScale", 1),
                    RegrowMultiplier = J.F(so, "regrowMultiplier", J.B(so, "woodsRegrow", false) ? 1 : 0),
                });
            }
            if (g.Calendar.Seasons.Count == 0) g.Calendar.Seasons.Add(new SeasonConfig { Name = "summer" });
        }
    }
}
