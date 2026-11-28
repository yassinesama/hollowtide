using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>
    /// The raw content files, read but not yet turned into tables. Load from a folder (dotnet, desktop) or from
    /// strings (Unity on the web, where files come as TextAssets). Then Sim.Create turns them into Core tables.
    /// </summary>
    public sealed class ContentSet
    {
        public static readonly string[] FileNames = { "items", "buildings", "enemies", "units", "waves", "seasons", "hero", "limits", "rings", "nodes", "tutorial", "tech", "advice" };

        public JObject Items, Buildings, Enemies, Units, Waves, Seasons, Hero, Limits;
        /// <summary>nodes.json: per node kind, its item, regrowPerSecond and maxAmount. Empty when the file is missing.</summary>
        public JObject Nodes = new JObject();
        /// <summary>rings.json: per ring number, a patch per file. Empty when the file is missing.</summary>
        public JObject Rings = new JObject();
        /// <summary>tutorial.json: its steps and pieces. Empty when the file is missing.</summary>
        public JObject Tutorial = new JObject();
        /// <summary>tech.json, the ember tree (8 Nov evening). Empty when the file is missing: no technologies.</summary>
        public JObject Tech = new JObject();
        /// <summary>19 Nov: advice.json, the advice lines and when each fires (the sim reads "id", "when" and "enemy"). Empty when missing.</summary>
        public JObject Advice = new JObject();

        /// <summary>
        /// The content one ring build sees: the normal files with rings.json[ring] laid on top. Two objects merge key by key
        /// (the patch wins on deeper keys), anything else (a number, a string, a list) is replaced whole. Same rule as content/ring_view.py.
        /// A ring with no entry gets the files unchanged. The original set is not changed.
        /// </summary>
        public ContentSet ForRing(int ring)
        {
            var patch = Rings[ring.ToString(System.Globalization.CultureInfo.InvariantCulture)] as JObject;
            if (patch == null) return this;
            JObject P(JObject baseFile, string name) => patch[name] is JObject p ? (JObject)Merge(baseFile, p) : baseFile;
            return new ContentSet
            {
                Items = P(Items, "items"), Buildings = P(Buildings, "buildings"), Enemies = P(Enemies, "enemies"), Units = P(Units, "units"),
                Waves = P(Waves, "waves"), Seasons = P(Seasons, "seasons"), Hero = P(Hero, "hero"), Limits = P(Limits, "limits"), Rings = Rings, Tutorial = Tutorial, Tech = Tech, Advice = Advice,
                Nodes = P(Nodes, "nodes"),
            };
        }

        internal static JToken Merge(JToken baseToken, JToken patch)
        {
            if (baseToken is JObject b && patch is JObject p)
            {
                var o = (JObject)b.DeepClone();
                foreach (var prop in p.Properties())
                    o[prop.Name] = o[prop.Name] != null ? Merge(o[prop.Name], prop.Value) : prop.Value.DeepClone();
                return o;
            }
            return patch.DeepClone();
        }

        /// <summary>Reads content/*.json from a folder.</summary>
        public static ContentSet FromDirectory(string dir)
        {
            var files = new Dictionary<string, string>();
            foreach (var name in FileNames)
            {
                string path = Path.Combine(dir, name + ".json");
                if (File.Exists(path)) files[name] = File.ReadAllText(path);
            }
            return FromJson(files);
        }

        /// <summary>From file name (without .json) to its text. units and limits may be missing.</summary>
        public static ContentSet FromJson(IDictionary<string, string> files)
        {
            JObject Get(string n, bool required)
            {
                if (files.TryGetValue(n, out var text)) return JObject.Parse(text);
                if (required) throw new ContentException(n + ".json is missing");
                return new JObject();
            }
            return new ContentSet
            {
                Items = Get("items", true), Buildings = Get("buildings", true), Enemies = Get("enemies", true),
                Units = Get("units", false), Waves = Get("waves", true), Seasons = Get("seasons", true),
                Hero = Get("hero", true), Limits = Get("limits", false), Rings = Get("rings", false), Nodes = Get("nodes", false), Tutorial = Get("tutorial", false), Tech = Get("tech", false), Advice = Get("advice", false),
            };
        }
    }

    public sealed class ContentException : Exception
    {
        public ContentException(string message) : base(message) { }
    }

    public sealed partial class GameContent
    {
        public GameTables Tables;

        public int MaxRing = 3;
        /// <summary>rings.json for the ring this content was built for (null when none): the sim lays its map part on the map.</summary>
        public JObject RingPatch;

        /// <summary>Builds the tables. maxRing drops buildings, enemies and units of later rings (1 for a ring one build). profile picks the limits block.</summary>
        public static GameContent Build(ContentSet c, int maxRing = 3, string profile = "desktop")
        {
            var g = new GameContent { MaxRing = maxRing, RingPatch = c.Rings[maxRing.ToString(CultureInfo.InvariantCulture)] as JObject };
            c = c.ForRing(maxRing);
            ReadTech(c, g);
            lengthScale = J.S(c.Limits, "lengthsIn") == "tiles" ? TileSize : 1f;
            var t = new GameTables();
            g.Tables = t;
            ReadItemsAndNodes(c, g, t, maxRing);
            ReadLimits(c, g, t, profile);   // limits first: they size everything
            ReadEnemies(c, g, t, maxRing);   // before buildings, so spawns can refer to them
            LinkEnemies(c, t);
            ReadUnits(c, t, maxRing);
            ReadHero(c, g, t);
            ReadTakes(c, t);   // an enemy's "takes" may name a unit kind, the hero too
            ReadBuildings(c, g, t, maxRing);   // buildings, belts, walls, traps
            ReadSeasons(c, g);

            // Waves.
            g.Waves.NightlyGrowth = J.F(c.Waves, "nightlyGrowth", 1.2f);
            g.Waves.NightlyStrength = J.F(c.Waves, "nightlyStrength", 1f); ReadWaveNeeds(c.Waves, g);
            ReadNights(c.Waves, t, c.Enemies, g.Waves, "waves.json");

            ReadWallKindScales(c, t);   // once the walls are known
            ReadAdvice(c, g, t);
            ReadPrefers(c, t);         // once the buildings are known
            ReadShotFlights(c, t);     // rules 113: once every projectile and building is known

            t.Seal();
            return g;
        }
    }
}
