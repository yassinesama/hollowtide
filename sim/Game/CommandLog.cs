using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>
    /// One run's commands as JSON lines, to replay a player's game headless. The first line is the header:
    ///   {"seed": 1, "map": "first.json", "ring": 0}
    /// then one line per applied command, in order, with the tick it was applied before:
    ///   {"tick": 1234, "cmd": "PlaceBelt", "args": {"Points": [{"x": -8, "y": 10}, {"x": -8, "y": 6}]}}
    /// "cmd" is the command's type name, "args" its fields by name (Vec2 as {"x", "y"}). Write with Header and Line, read with Read.
    /// </summary>
    public static class CommandLog
    {
        static readonly JsonSerializer Json = JsonSerializer.Create(new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore, Converters = { new Vec2Converter() } });

        /// <summary>A Vec2 as {"x": .., "y": ..}, nothing else.</summary>
        sealed class Vec2Converter : JsonConverter<Vec2>
        {
            public override void WriteJson(JsonWriter writer, Vec2 v, JsonSerializer serializer)
            {
                writer.WriteStartObject();
                writer.WritePropertyName("x"); writer.WriteValue(v.x);
                writer.WritePropertyName("y"); writer.WriteValue(v.y);
                writer.WriteEndObject();
            }

            public override Vec2 ReadJson(JsonReader reader, Type objectType, Vec2 existing, bool hasExisting, JsonSerializer serializer)
            {
                var o = JObject.Load(reader);
                return new Vec2((float)o["x"], (float)o["y"]);
            }
        }

        public static string Header(ulong seed, string map, int ring, bool tutorial = false, bool legacyBelts = false, int guided = 0, bool dayCircleAtNight = false, bool oldDeposits = false)
        {
            var o = new JObject { ["seed"] = seed, ["map"] = map, ["ring"] = ring, ["sim"] = SimBuild.Commit, ["content"] = SimBuild.ContentCommit }; // the build stamp (11 Nov night)
            if (tutorial) o["tutorial"] = true;
            if (tutorial) o["guided"] = guided;                             // 12 Nov: the guided start's game
            if (legacyBelts) o["legacyBelts"] = true;                       // 12 Nov: a game begun before the belt rule keeps the old joins
            if (!dayCircleAtNight) o["nightCircle"] = true;                 // 14 Nov: begun with the small build circle at night
            if (!oldDeposits) o["deposits"] = true;                         // 14 Nov: begun with 4 mines a deposit and deposits that never run out
            return o.ToString(Formatting.None);
        }

        public static string Line(int tick, Command c)
        {
            var args = JObject.FromObject(c, Json);
            args.Remove("EqualityContract");
            return new JObject { ["tick"] = tick, ["cmd"] = c.GetType().Name, ["args"] = args }.ToString(Formatting.None);
        }

        /// <summary>The last line of a replay file: the tick its claim holds at, the claim in words, the world hash there.</summary>
        public static string End(int tick, IEnumerable<string> assertions, ulong hash)
            => new JObject { ["tick"] = tick, ["assertions"] = new JArray(assertions), ["hash"] = hash.ToString("x16") }.ToString(Formatting.None);

        public sealed class Log
        {
            public ulong Seed = 1;
            public string Map = "first.json";
            public int Ring = 3;
            /// <summary>The build stamp the log was written under (SimBuild), or null for a log from before 12 Nov.</summary>
            public string SimCommit, ContentCommit;
            /// <summary>Lay its belts by the old joining rule (World.LegacyBeltJoins): begun before 12 Nov.</summary>
            public bool LegacyBelts;
            /// <summary>14 Nov: begun with the small build circle at night (header "nightCircle"); without it the day's circle holds at night (Sim.DayCircleAtNight).</summary>
            public bool NightCircle;
            /// <summary>14 Nov: begun with the deposit rules (header "deposits"); without it, no mine cap and deposits run out (World.OldDeposits).</summary>
            public bool Deposits;

            /// <summary>14 Nov: sets a sim just created for this log to the rules it was begun under (night circle, deposits; the belt joins stay the caller's).</summary>
            public void RulesOn(Sim sim)
            {
                sim.DayCircleAtNight = !NightCircle;
                sim.World.OldDeposits = !Deposits;
            }
            /// <summary>Played in tutorial mode (SimOptions.Tutorial).</summary>
            public bool Tutorial;
            /// <summary>The guided game played (SimOptions.GuidedGame), 0 the first.</summary>
            public int GuidedGame;
            /// <summary>A tutorial log from before the guided start (no "guided"): it was First Night, by id.</summary>
            public string GuidedId;
            public readonly List<(int tick, Command cmd)> Commands = new List<(int, Command)>();
            /// <summary>From a last line with no cmd: the tick the claim holds at (0 none), the claim in words, the world hash at that tick.</summary>
            public int EndTick;
            public readonly List<string> Assertions = new List<string>();
            public string Hash;
            /// <summary>Lines that could not be read, with why (an unknown command, a bad field).</summary>
            public readonly List<string> Problems = new List<string>();
        }

        /// <summary>The junction kind's key (7 Nov): one piece in place of the fork and the merge.</summary>
        public const string Junction = "belt_junction";

        /// <summary>
        /// A command from before the junction, as it reads now: a fork or a merge is placed as a junction where it stood. Anything else is
        /// returned as it is. Read does this for saved games; a stamp kept on the screen side passes its commands through it too.
        /// </summary>
        public static Command Upgrade(Command c)
        {
            switch (c)
            {
                case PlaceSplitter sp: return new PlaceBuilding(Junction, sp.Pos, 0);
                case PlaceBuilding pb when pb.Kind == "belt_merge": return pb with { Kind = Junction, Rotation = 0 };
                default: return c;
            }
        }

        public static Log Read(IEnumerable<string> lines)
        {
            var log = new Log();
            bool first = true;
            int n = 0;
            foreach (var raw in lines)
            {
                n++;
                if (string.IsNullOrWhiteSpace(raw)) continue;
                try
                {
                    var o = JObject.Parse(raw);
                    if (first && o["cmd"] == null)
                    {
                        log.Seed = o["seed"] != null ? (ulong)o["seed"] : 1;
                        log.Map = (string)o["map"] ?? log.Map;
                        log.Ring = o["ring"] != null ? (int)o["ring"] : log.Ring;
                        log.Tutorial = o["tutorial"] != null && (bool)o["tutorial"];
                        log.GuidedGame = o["guided"] != null ? (int)o["guided"] : -1;
                        if (log.Tutorial && o["guided"] == null) log.GuidedId = "first-night";
                        log.SimCommit = (string)o["sim"]; log.ContentCommit = (string)o["content"];
                        // 12 Nov: a log with no build stamp was begun before the belt rule; one stamped later says so itself.
                        log.LegacyBelts = log.SimCommit == null || (o["legacyBelts"] != null && (bool)o["legacyBelts"]);
                        log.NightCircle = o["nightCircle"] != null && (bool)o["nightCircle"];
                        log.Deposits = o["deposits"] != null && (bool)o["deposits"];
                        first = false;
                        continue;
                    }
                    first = false;
                    if (o["cmd"] == null)
                    {
                        log.EndTick = o["tick"] != null ? (int)o["tick"] : 0;
                        log.Hash = (string)o["hash"];
                        if (o["assertions"] is JArray said) foreach (var a in said) log.Assertions.Add((string)a);
                        else if (o["assertions"] != null) log.Assertions.Add((string)o["assertions"]);
                        continue;
                    }
                    string name = (string)o["cmd"];
                    var type = typeof(Command).Assembly.GetType("Hollowtide.Game." + name);
                    if (type == null || !typeof(Command).IsAssignableFrom(type)) { log.Problems.Add($"line {n}: unknown command {name}"); continue; }
                    var cmd = (Command)((JObject)o["args"] ?? new JObject()).ToObject(type, Json);
                    log.Commands.Add(((int)o["tick"], Upgrade(cmd)));
                }
                catch (Exception e) { log.Problems.Add($"line {n}: {e.Message}"); }
            }
            return log;
        }
    }
}
