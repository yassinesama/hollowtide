using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    // Reads content/buildings.json: each building row, its role, its sides, the hearthfire and its levels.
    public sealed partial class GameContent
    {
        public readonly List<HearthfireLevel> HearthfireLevels = new List<HearthfireLevel>();
        public int HearthfireKind = -1, OutpostKind = -1;
        /// <summary>The core level the stone upgrade needs.</summary>
        public int ReinforceLevel = 1;
        /// <summary>18 Nov: the fire level the iron upgrade (level 3) needs (the hearthfire row's "ironUpgradeLevel"; absent: ReinforceLevel).</summary>
        [SaveAdded(14)] public int IronUpgradeLevel = 1;
        public float OutpostReveal = 14, OutpostSeesRiftWithin = 14;

        /// <summary>
        /// The sockets of a building kind turned by a rotation, from the catalog alone (no world needed): each as its side (0 north,
        /// 1 east, 2 south, 3 west) and whether belts go in there; inputs first, then outputs, sides in that order. The very sides
        /// placement and Check link belts to. Empty for "splitter" (a fork has no fixed sides) and for an unknown kind.
        /// </summary>
        public IReadOnlyList<(int side, bool input)> Sockets(string kind, int rotation)
        {
            var list = new List<(int, bool)>();
            int k = Tables.FindBuilding(kind);
            if (k < 0) return list;
            int rot = ((rotation % 360) + 360) % 360 / 90 * 90;
            int ins = Sides.Rotate(World.InSidesFor(Tables.Buildings[k]), rot), outs = Sides.Rotate(World.OutSidesFor(Tables.Buildings[k]), rot);
            for (int s = 0; s < 4; s++) if ((ins & (1 << s)) != 0) list.Add((s, true));
            for (int s = 0; s < 4; s++) if ((outs & (1 << s)) != 0) list.Add((s, false));
            return list;
        }

        /// <summary>A list of side names ("north", "east", "south", "west") as Sides bits. An unknown name is a content error.</summary>
        static int SideBits(JToken token, string row, string key)
        {
            int bits = 0;
            foreach (var x in token is JArray a ? (IEnumerable<JToken>)a : new[] { token })
            {
                int bit = Sides.Parse((string)x);
                if (bit == 0) throw new ContentException($"{row} \"{key}\" has unknown side {x}");
                bits |= bit;
            }
            return bits;
        }

        /// <summary>11 Nov: within this many metres of the core the hero heals HeroHealPerSecond and every other unit UnitHealPerSecond; nowhere else.</summary>
        public float HealRadius, HeroHealPerSecond, UnitHealPerSecond;

        /// <summary>buildings.json: the belt rows, the walls, the traps and every building of the ring.</summary>
        static void ReadBuildings(ContentSet c, GameContent g, GameTables t, int maxRing)
        {
            foreach (var p in c.Buildings.Properties())
            {
                var b = p.Value as JObject;
                if (b == null) continue;
                if (ReadBeltRow(g, t, p.Name, b, maxRing)) continue;
                if (p.Name == "walls") { ReadWalls(t, b, maxRing); continue; }
                if (J.I(b, "ring", 1) > maxRing) continue;
                string kind = J.S(b, "kind") ?? (p.Name == "belt_junction" || p.Name == "belt_merge" ? "merge" : null); // the junction: one tile, belts in and out on any side
                if (kind == "trap") { ReadTrap(t, p.Name, b); continue; }   // 17 Nov: the stake trap, its own table
                ReadBuilding(g, t, p.Name, b, kind);
            }
            if (g.HearthfireKind < 0) throw new ContentException("buildings.json has no hearthfire");
            // A step that changes the material and does not say its own takes the game's: how much sturdier stone and iron are (limits),
            // and the fire level each needs (the hearthfire row, read by now whatever its place in the file).
            foreach (var bk in t.Buildings)
                if (bk.Tiers != null)
                    foreach (var tier in bk.Tiers)
                    {
                        if (tier.Material == 0) { if (tier.UnlockLevel < 0) tier.UnlockLevel = 0; continue; }
                        if (tier.HpScale <= 0 && tier.Hp <= 0) tier.HpScale = tier.Material == Materials.Stone ? g.StoneHpScale : g.IronHpScale;
                        if (tier.UnlockLevel < 0) tier.UnlockLevel = tier.Material == Materials.Stone ? g.ReinforceLevel : g.IronUpgradeLevel;
                    }
            if (g.HearthfireLevels.Count == 0) g.HearthfireLevels.Add(new HearthfireLevel { Level = 1, UnitCap = 5, RevealRadius = 20 });
        }

        /// <summary>A building row: its numbers, then what its kind adds (ReadRole), then its sides and switches. A maker with no recipe and a tower with no feed are left out.</summary>
        static void ReadBuilding(GameContent g, GameTables t, string name, JObject b, string kind)
        {
            var itemAllowed = g.ItemAllowed;
            var bk = new GameBuildingKind
            {
                Ring = J.I(b, "ring", 1), ContentKind = kind,
                Name = name, Cost = CostOf(t, b["cost"]), Hp = J.F(b, "hp", 100), Size = J.F(b, "tiles", 1) * TileSize, Depth = J.F(b, "depth", 0) * TileSize,
                HopperMax = J.I(b, "hopperMax", 10), Range = Len(b, "range", 8), MinRange = Len(b, "minRange", 0),
                HitsAir = J.B(b, "hitsAir", false), HitsGround = J.B(b, "hitsGround", true), PiercesDome = J.B(b, "piercesDome", false), ShorePlacement = J.S(b, "placement") == "shore", HitsWaterOnly = J.B(b, "hitsWaterOnly", false), WallRepairPerSecond = J.F(b, "wallRepairPerSecond", 0),
                SecondsPerItem = J.F(b, "secondsPerItem", 1), RevealRadius = Len(b, "revealRadius", 6), WorkRadius = Len(b, "workRadius", 0),
            };
            bk.InputCap = bk.HopperMax;
            bk.BuildSeconds = J.F(b, "buildSeconds", 0);
            bk.Level = J.I(b, "level", 1);
            bk.Retired = J.B(b, "retired", false);
            bk.AimDensest = J.S(b, "aim") == "densest";
            bk.VolleyArrows = J.I(b, "volleyArrows", 0);
            bk.Tiers = ReadTiers(t, name, b);
            if (b["nodeKinds"] is JArray nkArr)
            {
                var kinds = new List<int>();
                foreach (var x in nkArr) { int nk = t.NodeKinds.Find((string)x); if (nk >= 0) kinds.Add(nk); }
                bk.NodeKinds = kinds.ToArray();
            }
            ReadRole(g, t, bk, name, b, kind, itemAllowed); CheckTierStock(bk, name); ReadIntercepts(t, bk, name, b); ReadGarrison(t, bk, name, b); ReadOnNode(bk, b); ReadLanes(bk, name, b); ReadHandover(bk, b);   // rules 134; FTT-307; FTT-371; FTT-369
            // DESIGN.md, 8 Nov, "Makers take in at the back and give out at the front": "in" and "out" list side names at rotation 0.
            if (b["in"] != null) bk.InSides = SideBits(b["in"], name, "in");
            bk.MaxPerMap = J.I(b, "maxPerMap", 0);
            if (b["maxByLevel"] is JArray caps) { bk.MaxByLevel = new int[caps.Count]; for (int i = 0; i < caps.Count; i++) bk.MaxByLevel[i] = (int)caps[i]; } if (b["maxByLevelOn"] is JArray on) { bk.MaxByLevelOn = new int[on.Count]; for (int i = 0; i < on.Count; i++) if ((bk.MaxByLevelOn[i] = t.NodeKinds.Find((string)on[i])) < 0) throw new ContentException($"buildings.json {name}: maxByLevelOn names {on[i]}, no node kind"); }   // rules 109
            bk.Overflow = J.B(b, "overflow", false);
            bk.BeltGate = J.B(b, "beltGate", false);
            bk.Family = J.S(b, "family");
            if (b["doorTiles"] is JArray dt) bk.DoorTiles = dt.ToObject<int[]>();
            bk.BeltFilter = J.B(b, "beltFilter", false);
            bk.Watcher = J.B(b, "watcher", false);
            bk.Switch = J.B(b, "switch", false);   // 17 Nov, the lever switch
            bk.Lever = J.B(b, "lever", false);
            ReadBuildingNeeds(bk, b, "buildings.json " + name);
            if (J.S(b, "front") != null) bk.FrontSide = SideBits(new JArray(J.S(b, "front")), name, "front");
            if (b["out"] != null) bk.OutSides = SideBits(b["out"], name, "out"); ReadPort(bk, name, b);   // FTT-406, Content.Ports.cs
            if ((bk.Role == BuildingRole.Refiner || bk.Role == BuildingRole.Barracks) && bk.Recipes.Length == 0 && !bk.Retired) return; // a retired maker stays, so old saves still know it
            if (bk.Role == BuildingRole.Tower && Array.TrueForAll(bk.FeedByItem, f => f == null)) return;
            int idx = t.Buildings.Count;
            t.Buildings.Add(bk);
            if (kind == "hearthfire") g.HearthfireKind = idx;
            if (kind == "outpost") g.OutpostKind = idx;
        }

        /// <summary>What a building's kind adds to its row: its role and that role's own numbers.</summary>
        static void ReadRole(GameContent g, GameTables t, GameBuildingKind bk, string name, JObject b, string kind, bool[] itemAllowed)
        {
            switch (kind)
            {
                case "tower": bk.Role = BuildingRole.Tower; ReadTowerFeeds(t, bk, name, b, itemAllowed); break;
                case "refiner":
                case "barracks":
                    bk.Role = kind == "refiner" ? BuildingRole.Refiner : BuildingRole.Barracks;
                    bk.Recipes = Recipes(t, b["garrison"] ?? b["recipes"], name, itemAllowed);   // FTT-307: a garrison list is its recipes (ReadGarrison)
                    // 10 Nov: the stock a maker holds, each input item and its whole output; content "inputCap" and "outputCap".
                    bk.InputCap = J.I(b, "inputCap", bk.HopperMax);
                    bk.OutputCap = b["garrison"] != null ? 0 : NeedInt(b, "outputCap", "buildings.json " + name);
                    if (bk.Role == BuildingRole.Barracks && b["garrison"] == null)
                    {
                        // Up to queueMax more units of each kind: per item, queueMax times the most any one recipe needs of it.
                        bk.QueueMax = NeedInt(b, "queueMax", "buildings.json " + name);
                        bk.ItemCaps = new int[t.Items.Count];
                        foreach (var rec in bk.Recipes)
                            for (int i = 0; i < rec.In.Length; i++) bk.ItemCaps[rec.In[i]] = Math.Max(bk.ItemCaps[rec.In[i]], bk.QueueMax * rec.InCount[i]);
                    }
                    break;
                case "extractor":
                    bk.Role = BuildingRole.Extractor;
                    // With no belt (or a full one) it holds one item and stops: nothing is stockpiled to burst out when a belt comes.
                    bk.OutputCap = NeedInt(b, "outputCap", "buildings.json " + name);
                    bk.FewNodes = NeedInt(b, "fewNodes", "buildings.json " + name);   // 0: works by purity; the camp's few trees pace
                    break;
                case "unloader":
                    bk.Role = BuildingRole.Unloader;
                    bk.OutputCap = NeedInt(b, "outputCap", "buildings.json " + name);
                    bk.SecondsPerItem = 1f / Need(b, "itemsPerSecond", "buildings.json " + name);
                    break;
                case "merge": bk.Role = BuildingRole.Merge; break;
                case "storehouse": bk.Role = BuildingRole.Storehouse; break;
                case "outpost":
                    bk.Role = BuildingRole.Storehouse;
                    bk.NoLight = true;
                    g.OutpostReveal = Len(b, "revealRadius", 14);
                    bk.RevealRadius = g.OutpostReveal;
                    g.OutpostSeesRiftWithin = Len(b, "seesRiftWithin", 14);
                    break;
                case "hearthfire": ReadHearthfire(g, t, bk, b); break;
                default: bk.Role = BuildingRole.Plain; break;
            }
        }

        /// <summary>The fire's own row: its healing and its levels.</summary>
        static void ReadHearthfire(GameContent g, GameTables t, GameBuildingKind bk, JObject b)
        {
            // The base: whatever a belt or the hero brings joins the pile, like a storehouse. Growing it is a command.
            bk.Role = BuildingRole.Storehouse;
            bk.Removable = false;
            g.HealRadius = NeedLen(b, "healRadius", "buildings.json hearthfire");
            g.HeroHealPerSecond = Need(b, "heroHealPerSecond", "buildings.json hearthfire");
            g.UnitHealPerSecond = Need(b, "unitHealPerSecond", "buildings.json hearthfire");
            g.ReinforceLevel = J.I(b, "reinforceLevel", 1);
            g.IronUpgradeLevel = J.I(b, "ironUpgradeLevel", g.ReinforceLevel);
            if (b["levels"] is JArray levels)
                foreach (JObject l in levels)
                {
                    var bill = new List<(int, int)>();
                    if (l["toNext"] is JArray toNext)
                        foreach (JObject line in toNext) bill.Add((t.Items.Find(J.S(line, "item")), J.I(line, "count", 0)));
                    g.HearthfireLevels.Add(new HearthfireLevel { ToNext = bill, Level = J.I(l, "level", 1), WoodToReach = J.I(l, "woodToReach", 0), UnitCap = J.I(l, "unitCap", 5), RevealRadius = l["sightTiles"] != null ? J.F(l, "sightTiles", 10) * TileSize : Len(l, "revealRadius", 20), HealPerSecondByDay = Need(l, "healPerSecondByDay", "buildings.json hearthfire levels") });
                }
        }
    }
}
