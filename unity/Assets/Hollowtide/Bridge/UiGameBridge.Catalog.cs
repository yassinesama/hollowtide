using System;
using System.Collections.Generic;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // UiGameBridge, part: the screens catalog, filled from the one typed catalog of the content (sim/Game/Catalog.cs).
    public sealed partial class UiGameBridge
    {
        // The building card's facts, from the catalog's row: recipes (what goes in, what comes out, or a unit), what a tower eats in
        // its own order (every item it feeds on; 21 Nov: plain arrows feed the arrow tower now, so they are no longer left out), shots per item and damage where the row writes them,
        // and "takes anything" for the store and the fire.
        static void CardFields(BarRow row, Hollowtide.Game.BuildingRow spec)
        {
            row.recipes.Clear();
            foreach (var rc in spec.Recipes)
            {
                var r = new UiRecipe { unit = rc.Unit };
                foreach (var (item, count) in rc.In) r.input[item] = count;
                foreach (var (item, count) in rc.Out) r.output[item] = count;
                row.recipes.Add(r);
            }
            row.eats.Clear(); row.shotsPerItem.Clear();
            row.damage ??= new Dictionary<string, float>();
            row.damage.Clear();
            foreach (var it in spec.FeedPriority) if (!row.eats.Contains(it)) row.eats.Add(it);
            foreach (var f in spec.Feeds)
            {
                if (!row.eats.Contains(f.Item)) row.eats.Add(f.Item);
                if (f.ShotsPerItem != null) row.shotsPerItem[f.Item] = f.ShotsPerItem.Value;
                // The building card's damage a shot, per ammo item (content's "damage" on the feed).
                if (f.Damage != null) row.damage[f.Item] = f.Damage.Value;
                // Words for a feed, if content has them ("note" on a feed).
                if (f.Note != null) row.feedNote[f.Item] = f.Note;
            }
            row.takesAnything = spec.TakesAnything;
            // Its upgrade ladder in order, from the catalog (the rules' own tiers): the screens walk it for the next step's name, price and unlock.
            row.steps.Clear();
            foreach (var step in spec.Steps)
            {
                var t = step.Tier;   // what the building is from this step on, for the Upgrade button's hover (20 Nov)
                var us = new UiStep { name = step.Name, material = step.Material > 0 ? Hollowtide.Core.Materials.Names[step.Material] : null, unlockLevel = step.UnlockLevel, model = step.Model, rateScale = t.RateScale, damageScale = t.DamageScale, rangeScale = t.RangeScale, hp = t.Hp, hpScale = t.HpScale };
                foreach (var q in step.Price) us.price[q.Key] = Convert.ToInt32(q.Value);
                row.steps.Add(us);
            }
            // What an extractor row makes, from the nodes it stands on (the rules' own node to item table).
            if (row.makes.Count == 0) foreach (var item in spec.Makes) if (!row.makes.Contains(item)) row.makes.Add(item);
        }

        /// <summary>15 Nov: items content marks "retired" (plank): kept by the sim so old saves load, never shown in the pile.</summary>
        public static readonly HashSet<string> RetiredItems = new HashSet<string>();

        // 21 Nov (check B5c): what the screens ask of a building, wall or belt row, from the rules' Catalog row and typed kind, never from
        // a parse of buildings.json: its traits (role, shape, placement, belt flags, recipes making units, node kinds), its multipliers
        // per monster class and its ammo's own, piercesDome, and the shots one ammo item gives.
        static void HandBuildingFacts(Hollowtide.Game.Catalog cat, UiCatalog c)
        {
            var t = cat.Tables;
            var traits = new List<KeyValuePair<string, KindTraits>>();
            c.towerVs.Clear(); c.feedVs.Clear(); c.piercesDome.Clear();
            foreach (var r in cat.Buildings)
            {
                var k = r.Kind;
                bool gate = k != null && k.BeltGate, filter = k != null && k.BeltFilter, overflow = k != null && k.Overflow, watcher = k != null && k.Watcher;
                var nodeKinds = new List<string>();
                if (k?.NodeKinds != null) foreach (int nk in k.NodeKinds) nodeKinds.Add(t.NodeKinds[nk]);
                // A facing: the rules turn a block by its front only when it overflows, gates, filters or watches (every row content
                // gives a "front" is one of those); a plain junction has free sides.
                bool front = gate || filter || overflow || watcher;
                traits.Add(new KeyValuePair<string, KindTraits>(r.Id, KindTraits.Of(r.ContentKind, r.Shape, r.Placement, front, gate, filter, overflow, watcher,
                    r.Recipes.Exists(x => x.Unit != null), nodeKinds)));
                var vs = Doubles(r.Vs);
                if (vs != null) c.towerVs[r.Id] = vs;
                if (k is Hollowtide.Game.GameBuildingKind g && g.PiercesDome) c.piercesDome.Add(r.Id);
                if (r.Feeds.Count > 0)
                {
                    var feeds = new List<(string, Dictionary<string, double>)>();
                    foreach (var f in r.Feeds)
                    {
                        var fv = Doubles(f.Vs);
                        feeds.Add((f.Item, Same(fv, vs) ? null : fv));
                        if (f.ShotsPerItem is int per && per > 0) c.ammoPer[(r.Id, f.Item)] = ("shots", per);
                    }
                    c.feedVs[r.Id] = feeds;
                }
            }
            ContentData.HandTraits(traits);
        }

        static Dictionary<string, double> Doubles(Dictionary<string, float> d)
        {
            if (d == null) return null;
            var o = new Dictionary<string, double>();
            foreach (var kv in d) o[kv.Key] = kv.Value;
            return o;
        }

        static bool Same(Dictionary<string, double> a, Dictionary<string, double> b)
        {
            if (a == null || b == null) return a == b;
            if (a.Count != b.Count) return false;
            foreach (var kv in a) if (!b.TryGetValue(kv.Key, out var v) || Math.Abs(v - kv.Value) > 1e-6) return false;
            return true;
        }

        // The screens' catalog, filled from the ONE typed catalog of the content (sim/Game/Catalog.cs): this file parses nothing.
        public static UiCatalog MakeCatalog(IReadOnlyDictionary<string, string> content, int maxRing = int.MaxValue)
        {
            // The UI cannot see the sim: give it the sim's tile size before any row is sized in tiles.
            PlacementTool.Tile = Hollowtide.Game.GameContent.TileSize;
            var c = HollowtideCatalog.Create();
            c.maxRing = maxRing;
            Hollowtide.Game.Catalog cat;
            try { cat = ContentSource.Read(content); }
            catch (Exception e) { Debug.LogWarning("catalog: the content was not read, the screens keep their defaults: " + e.Message); return c; }
            // 21 Nov (check B5c): words.json from the rules' one reading of it, every section in file order.
            ContentData.HandWords(cat.Words, cat.WordSections);
            // 21 Nov (check B5c, one parser per file): each monster's and building's words, as the rules' content reader kept them.
            {
                var enemyWords = new Dictionary<string, ContentData.Words>();
                foreach (var e in cat.Enemies)
                    enemyWords[e.Id] = new ContentData.Words { displayName = e.DisplayName, plural = e.Plural, colour = e.Colour, counter = e.CounterLine, beats = e.Beats, specialName = e.SpecialName };
                ContentData.HandEnemyWords(enemyWords);
                var rowWords = new Dictionary<string, ContentData.Words>();
                foreach (var r in cat.Buildings)
                {
                    var w = new ContentData.Words { displayName = r.DisplayName, counter = r.CounterLine };
                    w.passives.AddRange(r.Passives);
                    rowWords[r.Id] = w;
                }
                ContentData.HandRowWords(rowWords);
            }
            // The loading screen's tips: advice.json's lines, from the rules' one reading of it.
            var tipLines = new List<string>();
            foreach (var a in cat.Advice.Values) tipLines.Add(a.Line);
            LoadingCover.HandTips(tipLines);
            // 21 Nov (check B5c): every item, from the rules' one reading of items.json: its shown name, colour, and picker group (raw,
            // junk, fed to a building) in content's order. The screens read no items.json.
            {
                var t = cat.Tables;
                var fed = new bool[t.Items.Count];
                foreach (var bk in t.Buildings)
                    if (bk.FeedByItem is var feeds && feeds != null)
                        for (int i = 0; i < feeds.Length && i < fed.Length; i++) if (feeds[i] != null) fed[i] = true;
                foreach (var i in cat.Items)
                {
                    int k = t.Items.Find(i.Id);
                    bool raw = k >= 0 && t.ItemRaw != null && k < t.ItemRaw.Length && t.ItemRaw[k];
                    bool junk = k >= 0 && t.ItemJunk != null && k < t.ItemJunk.Length && t.ItemJunk[k];
                    c.AddItem(i.Id, i.Plural ?? i.Name, i.Color, raw, junk, k >= 0 && fed[k]);
                }
            }
            // Rings for the admin panel: every item, enemy and unit kind, from content (missing means 0).
            foreach (var i in cat.Items) c.rings[i.Id] = i.Ring;
            foreach (var e in cat.Enemies) c.rings[e.Id] = e.Ring;
            foreach (var u in cat.Units) c.rings[u.Id] = u.Ring;
            RetiredItems.Clear();
            foreach (var i in cat.Items) if (i.Retired) RetiredItems.Add(i.Id);
            c.enemyOrder.Clear();
            c.bosses.Clear();
            // 18 Nov (ui abcc1990): the book's monster pages. Numbers from the monster's own kind; flies, boss and the best tower from
            // counters.json; what and special from content's own sentences (empty until content writes them).
            c.liveEffects = new HashSet<string>(Hollowtide.Game.TechEffects.Live);   // ui c8360c68, sim 85e87e2b: the tech effects the sim applies today
            c.heroAuraWords = cat.HeroAuraWhat;   // ui 53384837
            c.bookEnemies.Clear();
            foreach (var e in cat.Enemies)
            {
                c.AddEnemy(e.Id, e.Class);   // 21 Nov (check B5c): the class is the rules'
                if (e.Kind == null) continue;
                if (e.Boss) c.bosses.Add(e.Id);
                c.bookEnemies[e.Id] = new UiBookEnemy
                {
                    kind = e.Id, name = e.DisplayName ?? e.Id,
                    hp = e.Hp, speed = e.Speed, damage = e.Damage, attacksPerSecond = e.AttacksPerSecond,
                    flies = e.Counter?.Flies ?? e.Flies, boss = e.Counter?.Boss ?? e.Boss,
                    beatenBy = e.Counter?.BestTowerLabel,
                    what = e.What, special = e.Special,
                };
            }
            c.unitKinds.Clear();
            foreach (var u in cat.Units) c.unitKinds.Add(u.Id);
            HandBuildingFacts(cat, c);
            // Every map in content/maps, named by the map's "name".
            var maps = new List<(string, string)>();
            foreach (var id in cat.MapIds) maps.Add((id, cat.Map(id).Name ?? id));
            maps.Sort((a, b) => a.Item1 == GameMaps.Id(GameMaps.Tutorial) ? -1 : b.Item1 == GameMaps.Id(GameMaps.Tutorial) ? 1 : string.CompareOrdinal(a.Item1, b.Item1));
            if (maps.Count > 0) { c.maps.Clear(); c.maps.AddRange(maps); }
            // 17 Nov (ui 4cf251d, Yassine: "No handwritten plz"): the bar comes from content alone: content/bar.json's groups, and one
            // entry per building and wall kind not retired, each in its own "group". A retired kind gets no button; an old save's piece
            // keeps its name.
            {
                var groups = new List<Hollowtide.UI.BarGroup>();
                foreach (var g in cat.BarGroups) groups.Add(new Hollowtide.UI.BarGroup { id = g.Id, label = g.Label, icon = g.Icon, bestFirst = g.BestFirst });
                var entries = new List<Hollowtide.UI.BarEntry>();
                // The buildings first, then the wall kinds.
                foreach (bool walls in new[] { false, true })
                    foreach (var r in cat.Buildings)
                    {
                        if (r.IsWall != walls || r.Retired) continue;
                        float cost = 0f; foreach (var q in r.Price) cost += q.Value;
                        entries.Add(new Hollowtide.UI.BarEntry
                        {
                            name = r.Id, label = r.DisplayName, hint = r.What, group = r.Group, contentKind = r.ContentKind, shape = r.Shape,
                            level = r.Level, ring = r.Ring, order = r.BarOrder, costSum = cost,
                            wall = r.IsWall, gate = r.IsWall && r.GateTiles > 0, key = r.Key,
                        });
                    }
                if (groups.Count == 0) UnityEngine.Debug.LogWarning("bar: content has no bar.json groups; every button shows under \"?\"");
                c.LoadBar(entries, groups);
            }
            // The bar's rows carry their name, words, level and ring from their entry (LoadBar); here the prices, sizes and card facts.
            foreach (var row in c.rows)
            {
                var spec = cat.Building(row.kind);
                if (spec == null) continue;
                // A thing sold by the tile (a belt, a wall) shows that price; anything else its own.
                if (spec.PricePerTile != null || spec.Price.Count > 0)
                {
                    row.cost.Clear();
                    foreach (var p in spec.PricePerTile ?? spec.Price) row.cost[p.Key] = Convert.ToInt32(p.Value);
                    row.costIsPerMetre = spec.PricePerTile != null;
                }
                row.size = spec.Tiles * Hollowtide.Game.GameContent.TileSize;
                // A gate's width in tile edges (3), so its ghost is as long as content says.
                if (spec.GateTiles > 0) row.gateTiles = spec.GateTiles;
                // Price per tile with its decimals (belt wood 0.25); the UI rounds up like the sim.
                if (spec.PricePerTile != null) { row.perMetre.Clear(); foreach (var p in spec.PricePerTile) row.perMetre[p.Key] = p.Value; }
                CardFields(row, spec);
            }
            // One building, several buttons (the drill: Lumber camp on trees, Mine on rocks): each
            // entry in "barEntries" becomes its own row of the same kind, with its own words.
            // The default catalog may already hold several rows of that kind: all of them are replaced
            // by exactly one set, at the place of the first.
            var expanded = new HashSet<string>();
            for (int i = 0; i < c.rows.Count; i++)
            {
                var row = c.rows[i];
                var entries = cat.Building(row.kind)?.BarEntries;
                if (expanded.Contains(row.kind) || entries == null || entries.Count == 0) continue;
                expanded.Add(row.kind);
                var copies = new List<BarRow>();
                foreach (var e in entries)
                {
                    var r = row.Copy();
                    // What this entry makes: its own "makes" list if content has one, else the items
                    // of the nodes it stands on (woods: wood; the rock nodes: their ore).
                    r.makes = new List<string>(e.Makes);
                    if (e.DisplayName != null) r.label = e.DisplayName;
                    if (e.What != null) r.hint = e.What;
                    copies.Add(r);
                }
                string kind = row.kind;
                c.rows.RemoveAll(x => x.kind == kind);
                c.rows.InsertRange(Math.Min(i, c.rows.Count), copies);
                i += copies.Count - 1;
            }
            // The ember tree's technologies, the rules' own typed rows (the UI's twelve defaults when content has none).
            // Content writes the columns in lower case ("towers"); the UI's columns are "Towers", "Hero" and "Works".
            if (cat.Techs.Count > 0)
            {
                c.techs.Clear();
                foreach (var t in cat.Techs)
                {
                    string col = t.Column ?? "";
                    c.techs.Add(new TechRow
                    {
                        id = t.Id, column = col.Length > 0 ? char.ToUpperInvariant(col[0]) + col.Substring(1) : col,
                        tier = t.Tier, name = t.Name ?? t.Id, line = t.Line ?? "",
                        effect = t.Effect ?? "", amount = t.Amount,
                        // 18 Nov, the ember tree (ui d15320f1): its branch, fork, side and family, its price in embers, what it needs first.
                        branch = t.Branch, fork = t.Fork, side = t.Side, family = t.Family,
                        cost = t.Cost, requiresSideOf = t.RequiresSideOf,   // ui 428a8ecb: a fork id
                        requires = ReqList(t.Requires),
                    });
                }
            }
            return c;
        }
    }
}
