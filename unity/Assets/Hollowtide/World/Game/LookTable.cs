using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.World
{
    // 19 Nov, shift-audit (docs/code-audit.md, E1 and E2): the ONE table that says which part of the drawing code shows each enemy and
    // with what (Resources/World/Looks.json). The crowd, the creature look and the boss look read it; none of them types a kind's name
    // any more. A posed kind is not in the file: the present block of its pose table is its look (PosedPresenter).
    // To give a new enemy a look: a row in Looks.json, or a present block in its pose table. No code.
    public static class LookTable
    {
        static JObject table, enemies;
        static readonly Dictionary<string, string[]> lists = new Dictionary<string, string[]>();

        static JObject Enemies
        {
            get
            {
                if (enemies != null) return enemies;
                var text = Resources.Load<TextAsset>("World/Looks");
                if (text == null) { Debug.LogError("look table: Resources/World/Looks.json is missing; every enemy is drawn as the stand-in"); table = new JObject(); }
                else table = JObject.Parse(text.text);
                enemies = table["enemies"] as JObject ?? new JObject();
                foreach (var p in enemies.Properties().ToArray()) Like(p.Name, 0);
                return enemies;
            }
        }

        // 23 Nov (two archers, baby runner: one body, two kinds): an enemy row may say "like": another kind. It is that kind's row
        // with its own words laid over it (a block over a block word by word; a word set to null is taken away), so the second kind
        // types only what differs. Its drawn size follows the content: SizeShare below.
        static JObject Like(string kind, int depth)
        {
            if (!(enemies[kind] is JObject own) || !(own["like"] is JValue v) || own["_likeDone"] != null || depth > 8) return enemies[kind] as JObject;
            string like = (string)v;
            var basis = like != kind ? Like(like, depth + 1) : null;
            if (basis == null) { Debug.LogError($"look table: {kind} is like {like}, which has no row"); return own; }
            var made = (JObject)basis.DeepClone();
            made.Remove("like");
            Over(made, own);
            made["like"] = like;
            made["_likeDone"] = true;
            enemies[kind] = made;
            return made;
        }

        static void Over(JObject onto, JObject words)
        {
            foreach (var w in words.Properties())
            {
                if (w.Name == "_likeDone") continue;
                if (w.Value.Type == JTokenType.Null) onto.Remove(w.Name);
                else if (w.Value is JObject block && onto[w.Name] is JObject under) Over(under, block);
                else onto[w.Name] = w.Value.DeepClone();
            }
        }

        /// <summary>A skinned kind's "repaint" (23 Nov, two archers): the span of hues turned and the hue they become, in degrees. False when it has none.</summary>
        public static bool Repaint(string kind, out float from, out float till, out float to)
        {
            var r = Block(Block(Row(kind), "skinned"), "repaint");
            to = F(r, "to", float.NaN);
            if (!Pair(r, "hues", out from, out till) || float.IsNaN(to)) return false;
            return true;
        }

        /// <summary>The rules' size of an enemy kind by name (content "size"), set by the game at start; null in the editor.</summary>
        public static System.Func<string, float> ContentSize;

        /// <summary>
        /// How much bigger a "like" kind is drawn than the kind it copies: the ratio of their content sizes (a baby runner at two thirds
        /// of the runner's size is drawn at two thirds). 1 for any other kind, or when the sizes are not known.
        /// </summary>
        public static float SizeShare(string kind)
        {
            string like = S(Row(kind), "like");
            if (like == null || ContentSize == null) return 1f;
            float mine = ContentSize(kind), theirs = ContentSize(like);
            return mine > 0f && theirs > 0f ? mine / theirs : 1f;
        }

        /// <summary>The row of a building kind ("buildings"), null when it has none: such a kind is drawn from the model file of its own name.</summary>
        public static JObject Building(string kind) { var _ = Enemies; return kind != null ? table["buildings"]?[kind] as JObject : null; }
        /// <summary>A word of a building's row ("tower", "maker", "crew", "gather", "store", "hub", "block", "flash", "ammoPart"...), null when it has none.</summary>
        public static string BuildingWord(string kind, string key) => S(Building(kind), key);
        /// <summary>Whether a building's row has this word (any value but false), or has exactly this value for it.</summary>
        public static bool BuildingIs(string kind, string key, string value = null)
        {
            var v = Building(kind)?[key];
            if (v == null || (v.Type == JTokenType.Boolean && !(bool)v)) return false;
            return value == null || (v.Type == JTokenType.String && (string)v == value);
        }
        /// <summary>The building kinds whose row has this word (and this value, when given), in the table's order.</summary>
        public static string[] BuildingsWith(string key, string value = null) => KindsOf("buildings").Where(k => BuildingIs(k, key, value)).ToArray();
        /// <summary>The first of them, null when none: "the kind that is the hearth", "the kind that gathers wood".</summary>
        public static string BuildingWith(string key, string value = null) => BuildingsWith(key, value).FirstOrDefault();

        /// <summary>The row of a map node kind ("nodes": trees, rocks, ores), null when it has none: a brown boulder, mined.</summary>
        public static JObject Node(string kind) { var _ = Enemies; return kind != null ? table["nodes"]?[kind] as JObject : null; }
        /// <summary>What the hero swings at a map node of this kind ("nodes" tool): "chop", or null (the pick) when the kind has no row.</summary>
        public static string NodeTool(string kind) => S(Node(kind), "tool");
        /// <summary>Whether a node kind's row has this word ("trees", "untinted").</summary>
        public static bool NodeIs(string kind, string key) => Flag(Node(kind), key);
        /// <summary>A node kind's colour on the ground map and on its boulder; brown when it has none.</summary>
        public static Color NodeColour(string kind) => Colour(Node(kind)?["colour"], new Color(0.4f, 0.32f, 0.22f));

        /// <summary>The look row of an item ("items"), null when it has none: a sphere in its colour.</summary>
        public static JObject Item(string item) { var _ = Enemies; return item != null ? table["items"]?[item] as JObject : null; }
        /// <summary>Whether an item waits on the left of a maker's table ("waitsLeft" lists the maker words).</summary>
        public static bool ItemWaitsLeft(string item, string maker) => Item(item)?["waitsLeft"] is JArray a && a.Any(x => (string)x == maker);
        /// <summary>The colour an item's model is drawn in: its own (modelTint own), the item colour lightened (pale), or the item colour.</summary>
        public static Color ItemTint(string item, Color c) => S(Item(item), "modelTint") switch
        {
            "own" => Color.white,
            "pale" => Color.Lerp(c, Color.white, 0.2f) * 1.3f,
            _ => c,
        };
        /// <summary>Three numbers of a row as a vector, or the fallback.</summary>
        public static Vector3 Vec(JToken t, Vector3 or) => t is JArray a && a.Count >= 3 ? new Vector3((float)a[0], (float)a[1], (float)a[2]) : or;

        /// <summary>The row of a wall kind ("walls"), null when it has none.</summary>
        /// <summary>The row of a projectile ("shots", by the rules' name for it), null when it has none.</summary>
        public static JObject Shot(string name) { var _ = Enemies; return name != null ? table["shots"]?[name] as JObject : null; }
        public static bool ShotIs(string name, string key) => Flag(Shot(name), key);
        public static string ShotWord(string name, string key) => S(Shot(name), key);
        public static float ShotF(string name, string key, float or) => F(Shot(name), key, or);
        public static Color ShotColour(string name) => Colour(Shot(name)?["colour"], Color.white);
        /// <summary>The model files a projectile is drawn from, in order: its row's "models", else a file of its own name.</summary>
        public static string[] ShotModels(string name) => Shot(name)?["models"] is JArray a ? a.Select(x => (string)x).ToArray() : new[] { name };
        public static JObject Wall(string kind) { var _ = Enemies; return kind != null ? table["walls"]?[kind] as JObject : null; }
        /// <summary>The kinds of a section of the table, in the table's order.</summary>
        public static string[] KindsOf(string section) { var _ = Enemies; return table[section] is JObject o ? o.Properties().Select(x => x.Name).ToArray() : new string[0]; }
        /// <summary>A plain list of words at the top of the table ("beltShapes"), empty when missing.</summary>
        public static string[] List(string key) { var _ = Enemies; return table[key] is JArray a ? a.Select(x => (string)x).ToArray() : new string[0]; }
        /// <summary>A word of a row, null when the row or the word is missing.</summary>
        public static string S(JToken row, string key) => row != null && row[key] != null ? (string)row[key] : null;
        /// <summary>A yes or no of a row, no when missing.</summary>
        public static bool Is(JToken row, string key) => Flag(row, key);

        /// <summary>The row of an enemy kind, null when it has none (a posed kind, or one nothing draws).</summary>
        public static JObject Row(string kind) => kind != null ? Enemies[kind] as JObject : null;

        /// <summary>What draws the kind: "crowd", "creature", "boss", "posed", or null when nothing does.</summary>
        public static string By(string kind)
        {
            var row = Row(kind);
            if (row != null) return (string)row["by"];
            return PosedLook.HasPresent(kind) ? "posed" : null;
        }

        /// <summary>The kinds a part of the drawing code shows, in the file's order.</summary>
        public static string[] Kinds(string by)
        {
            if (!lists.TryGetValue(by, out var l)) lists[by] = l = Enemies.Properties().Where(p => p.Value is JObject o && (string)o["by"] == by).Select(p => p.Name).ToArray();
            return l;
        }

        /// <summary>The kinds whose row holds this block (for example "skinned").</summary>
        public static string[] KindsWith(string block)
        {
            string key = "with:" + block;
            if (!lists.TryGetValue(key, out var l)) lists[key] = l = Enemies.Properties().Where(p => p.Value is JObject o && o[block] != null).Select(p => p.Name).ToArray();
            return l;
        }

        // 23 Nov (monster audit): the per kind sections beside "enemies" ("clips", "effects") follow "like" too, word by word: a kind's
        // own word, else its like parent's (and so on up). A like kind types a row there only for what differs.
        static JToken Word(string section, string kind, string key)
        {
            for (int depth = 0; kind != null && depth < 8; depth++)
            {
                if (table[section]?[kind] is JObject row && row.TryGetValue(key, out var v)) return v.Type == JTokenType.Null ? null : v;
                kind = S(Row(kind), "like");
            }
            return null;
        }

        /// <summary>An effect of a kind, whatever draws it ("effects": kind: key), as text; null when it has none. "true" for a flag.</summary>
        public static string Effect(string kind, string key)
        {
            if (kind == null) return null;
            var _ = Enemies;
            var v = Word("effects", kind, key);
            return v == null ? null : v.Type == JTokenType.Boolean ? ((bool)v ? "true" : null) : (string)v;
        }

        /// <summary>
        /// How feel's motion code moves a creature, from its row's "motion" block: its type (walker, kite, eel), a walker's gait, and
        /// its traits. The motion code asks for a trait ("heavy", "wades", "raises"), never for a kind by name.
        /// </summary>
        public sealed class Motion
        {
            public string Type = "none";
            public bool HasGait; public float Period, Thigh, Knee, Arm, L1, L2; public bool ArmL, ArmR;
            public (string part, float rx)[] Up = new (string, float)[0], Hit = new (string, float)[0];
            public bool Heavy, Shield, Bow, Crossbow, Wades, Raises, Staff;
            public float SlamShake = 0.12f, WalkLean, HipsRoll, Follow = 6f, FollowWalk = -1f;
            public string DeathEvent;
        }
        static readonly Dictionary<string, Motion> motions = new Dictionary<string, Motion>();
        static (string, float)[] Turns(JToken t) => t is JArray a ? a.Select(x => ((string)x[0], (float)x[1])).ToArray() : new (string, float)[0];
        static bool Flag(JToken o, string key) => o != null && o[key] != null && (bool)o[key];
        public static Motion MotionOf(string kind)
        {
            if (kind == null) return new Motion();
            if (motions.TryGetValue(kind, out var m)) return m;
            m = new Motion();
            if (Row(kind)?["motion"] is JObject o)
            {
                m.Type = (string)o["type"] ?? "walker";
                if (o["gait"] is JObject g)
                {
                    m.HasGait = true;
                    m.Period = F(g, "period", 1.5f); m.Thigh = F(g, "thigh", 20f); m.Knee = F(g, "knee", 30f); m.Arm = F(g, "arm", 0f);
                    // Leg lengths are in the body's own units (the hips move in their parent's frame, which carries the body's scale), so a
                    // "like" kind drawn smaller needs no change here (b293e7e7 scaled them twice; reverted 23 Nov).
                    m.L1 = F(g, "l1", 0.4f); m.L2 = F(g, "l2", 0.4f); m.ArmL = Flag(g, "armL"); m.ArmR = Flag(g, "armR");
                    m.Up = Turns(g["up"]); m.Hit = Turns(g["hit"]);
                }
                m.Heavy = Flag(o, "heavy"); m.Shield = Flag(o, "shield"); m.Bow = Flag(o, "bow"); m.Crossbow = Flag(o, "crossbow");
                m.Wades = Flag(o, "wades"); m.Raises = Flag(o, "raises"); m.Staff = Flag(o, "staff");
                m.SlamShake = F(o, "slamShake", 0.12f); m.WalkLean = F(o, "walkLean", 0f); m.HipsRoll = F(o, "hipsRoll", 0f);
                m.Follow = F(o, "follow", 6f); m.FollowWalk = F(o, "followWalk", -1f);
                m.DeathEvent = (string)o["deathEvent"];
            }
            return motions[kind] = m;
        }

        /// <summary>
        /// One of our soldiers, from its row in the "units" section: its model, texture, tint and glow, its attack clip, the pack
        /// props it never shows, and its traits. The drawing code asks for a trait (Bow, Shield, HandFlame), never for a kind by name.
        /// </summary>
        public sealed class UnitRow
        {
            public string Model, Texture, Attack;
            public Color Tint = Color.white, Glow = Color.black;
            public string[] Hide = new string[0];
            public bool Bow, Shield, HandFlame, BowOnlyInUse;
            public float RunAbove;   // "runAbove": metres a second above which it shows the run clip, not the walk (0: never; FTT-310, the garrison runs to a monster)
        }
        static readonly Dictionary<string, UnitRow> unitRows = new Dictionary<string, UnitRow>();

        /// <summary>
        /// The row of a soldier kind. A kind the table does not have gives null and one error line in the log, the first time it is
        /// asked for: there is no default body, so a soldier added to content with no look shows as missing, never as another soldier.
        /// </summary>
        public static UnitRow Unit(string kind)
        {
            if (kind == null) return null;
            if (unitRows.TryGetValue(kind, out var u)) return u;
            var _ = Enemies;
            return unitRows[kind] = ReadUnit(table["units"]?[kind], $"the soldier {kind}", "units");
        }

        /// <summary>
        /// The hero's body, from the top level "hero" section: the same shape as a soldier's row (model, texture, attack clip,
        /// hide, traits), read by the same reader (21 Nov, his own model replaced the Barbarian). Null and one error line when missing.
        /// </summary>
        public static UnitRow Hero
        {
            get
            {
                if (heroRead) return heroRow;
                var _ = Enemies;
                heroRead = true;
                return heroRow = ReadUnit(table["hero"], "the hero", "hero");
            }
        }
        static UnitRow heroRow;
        static bool heroRead;

        static UnitRow ReadUnit(JToken row, string who, string section)
        {
            if (!(row is JObject o)) { Debug.LogError($"look table: no row for {who} in Looks.json {section}; it is not drawn"); return null; }
            var u = new UnitRow
            {
                Model = (string)o["model"], Texture = (string)o["texture"], Attack = Clip((string)o["attack"]),
                Tint = Colour(o["tint"], Color.white), Glow = Colour(o["glow"], Color.black),
                Hide = o["hide"] is JArray h ? h.Select(x => (string)x).ToArray() : new string[0],
                Bow = Flag(o, "bow"), Shield = Flag(o, "shield"), HandFlame = Flag(o, "handFlame"), BowOnlyInUse = Flag(o, "bowOnlyInUse"), RunAbove = o["runAbove"] != null ? (float)o["runAbove"] : 0f,
            };
            if (u.Model == null || u.Attack == null) { Debug.LogError($"look table: {who} needs a model and an attack clip in Looks.json {section}; it is not drawn"); return null; }
            return u;
        }

        /// <summary>The sound clip a moment of a kind is recorded under, and how far before the still it starts ("clips": kind: moment); null when none.</summary>
        public static (string name, float lead) MomentClip(string kind, string moment)
        {
            var _ = Enemies;
            return kind != null && Word("clips", kind, moment) is JArray a && a.Count >= 2 ? ((string)a[0], (float)a[1]) : ((string)null, 0f);
        }

        /// <summary>The body shown for a kind that has no crowd row: never seen when another part draws it.</summary>
        public static JObject Standin { get { var _ = Enemies; return table["standin"] as JObject ?? new JObject { ["model"] = "Characters/Skeleton_Minion", ["walk"] = "WalkA" }; } }

        /// <summary>A "baked" block: the attack clip, what it holds, and its extra poses as (pose state name, clip, pose name).</summary>
        public sealed class BakedLook { public string Attack, Prop; public (string state, string clip, string pose)[] Poses; }
        public static BakedLook Baked(string kind)
        {
            if (!(Row(kind)?["baked"] is JObject b)) return null;
            var look = new BakedLook { Attack = Clip((string)b["attack"]), Prop = (string)b["prop"] };
            if (b["poses"] is JArray list) look.Poses = list.Select(p => ((string)p[0], Clip((string)p[1]), (string)p[2])).ToArray();
            return look;
        }

        /// <summary>Two numbers of a row (for example "ownScale": [0.375, 4]); false when the row has none.</summary>
        public static bool Pair(string kind, string key, out float a, out float b) => Pair(Row(kind), key, out a, out b);
        /// <summary>A block inside any row (a shot's "grows"); null when it has none.</summary>
        public static JObject Block(JToken row, string key) => row?[key] as JObject;
        /// <summary>A colour a row holds under this key as [r, g, b], or the default.</summary>
        public static Color Colour(JToken row, string key, Color or) => Colour(row?[key], or);
        /// <summary>Two numbers a block of any row holds as [a, b] (a shot's "grows" glow); false when it has none.</summary>
        public static bool Pair(JToken row, string key, out float a, out float b)
        {
            a = b = 0f;
            if (!(row?[key] is JArray list) || list.Count < 2) return false;
            a = (float)list[0]; b = (float)list[1];
            return true;
        }

        /// <summary>A number at the top of the look table ("wallTall"), or the default.</summary>
        public static float Number(string key, float or) { var _ = Enemies; return F(table, key, or); }
        /// <summary>The words listed under a key of a row ("items": ["copper"]), empty when none.</summary>
        public static string[] Words(JToken row, string key) => row?[key] is JArray a ? a.Select(x => (string)x).ToArray() : new string[0];
        /// <summary>A named block at the top of the look table ("shock"), or null.</summary>
        public static JObject Section(string key) { var _ = Enemies; return table[key] as JObject; }
        /// <summary>A number of the "opening" block at the top of the look table (the new game's camera glide), or the default.</summary>
        public static float Opening(string key, float or) { var _ = Enemies; return F(table["opening"], key, or); }
        public static float F(JToken row, string key, float or) => row != null && row[key] != null ? (float)row[key] : or;

        public static Color Colour(JToken t, Color or)
        {
            if (!(t is JArray a) || a.Count < 3) return or;
            return new Color((float)a[0], (float)a[1], (float)a[2], a.Count > 3 ? (float)a[3] : 1f);
        }

        /// <summary>A clip named as in Clips.cs ("RunC" is Clips.RunC); null when the row names none or the name is unknown.</summary>
        public static string Clip(string name)
        {
            if (name == null) return null;
            var f = typeof(Clips).GetField(name);
            if (f == null) { Debug.LogError($"look table: no clip called {name} in Clips.cs"); return null; }
            return f.GetValue(null) as string;
        }
    }
}
