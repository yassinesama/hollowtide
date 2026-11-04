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

        public static string Header(ulong seed, string map, int ring)
            => new JObject { ["seed"] = seed, ["map"] = map, ["ring"] = ring }.ToString(Formatting.None);

        public static string Line(int tick, Command c)
        {
            var args = JObject.FromObject(c, Json);
            args.Remove("EqualityContract");
            return new JObject { ["tick"] = tick, ["cmd"] = c.GetType().Name, ["args"] = args }.ToString(Formatting.None);
        }

        public sealed class Log
        {
            public ulong Seed = 1;
            public string Map = "first.json";
            public int Ring = 3;
            public readonly List<(int tick, Command cmd)> Commands = new List<(int, Command)>();
            /// <summary>Lines that could not be read, with why (an unknown command, a bad field).</summary>
            public readonly List<string> Problems = new List<string>();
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
                        first = false;
                        continue;
                    }
                    first = false;
                    string name = (string)o["cmd"];
                    var type = typeof(Command).Assembly.GetType("Hollowtide.Game." + name);
                    if (type == null || !typeof(Command).IsAssignableFrom(type)) { log.Problems.Add($"line {n}: unknown command {name}"); continue; }
                    var cmd = (Command)((JObject)o["args"] ?? new JObject()).ToObject(type, Json);
                    log.Commands.Add(((int)o["tick"], cmd));
                }
                catch (Exception e) { log.Problems.Add($"line {n}: {e.Message}"); }
            }
            return log;
        }
    }
}
