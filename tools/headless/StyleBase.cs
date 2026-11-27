using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Headless
{
    /// <summary>
    /// 19 Nov night (Yassine via design, "his style base"): test a night on any map without his saves.
    ///   his-layout state                     prints his base at that dusk as JSON: core level, towers (kind, place, turn, level), walls and
    ///                                        gates (kind, ends), traps, the hero's place.
    ///   style-night map.json layout wave     a new game on the map with that base built (same kinds, levels and places), towers kept full
    ///                                        (stone arrows for arrow towers, arrow bundles for volley and ballista), focus as he plays
    ///                                        (ballista strongest, volley lowest life, arrow towers archers, the hero archers), the hero
    ///                                        by the towers, then the wave played to dawn. A lost night says what was still alive near the fire.
    /// </summary>
    static class StyleBase
    {
        public static int Layout(string content, string state)
        {
            var o = LayoutOf(HisNights.Load(content, state));
            o.AddFirst(new JProperty("state", Path.GetFileName(state)));
            Console.WriteLine(o.ToString(Newtonsoft.Json.Formatting.None));
            return 0;
        }

        /// <summary>The base standing in a game, in the his-bases format (21 Nov: also each bot's base at each dusk, for map-shot).</summary>
        public static JObject LayoutOf(Hollowtide.Game.Sim sim)
        {
            var w = sim.World; var t = sim.Content.Tables;
            var towers = new JArray(); var walls = new JArray(); var traps = new JArray(); var others = new JArray();
            for (int b = 0; b < w.Buildings.High; b++)
            {
                if (!w.Buildings.IsAlive(b)) continue;
                var x = w.Buildings.Items[b];
                var k = t.Buildings[x.Kind];
                if (x.Wrecked) continue;
                // 19 Nov night: his other buildings too (camps, mines, makers), so bats find what they found in his game, not the fire.
                if (k.Role != BuildingRole.Tower) { if (k.Name != "hearthfire" && !k.Name.StartsWith("belt")) others.Add(new JObject { ["kind"] = k.Name, ["x"] = x.Pos.x, ["y"] = x.Pos.y, ["rot"] = x.Rotation }); continue; }
                towers.Add(new JObject { ["kind"] = k.Name, ["x"] = x.Pos.x, ["y"] = x.Pos.y, ["rot"] = x.Rotation, ["level"] = x.Material });
            }
            for (int s = 0; s < w.Walls.High; s++)
            {
                if (!w.Walls.IsAlive(s)) continue;
                var x = w.Walls.items[s];
                walls.Add(new JObject { ["kind"] = t.Walls[x.Kind].Name, ["from"] = new JArray(x.From.x, x.From.y), ["to"] = new JArray(x.To.x, x.To.y) });
            }
            for (int s = 0; s < w.Traps.High; s++)
            {
                if (!w.Traps.IsAlive(s)) continue;
                var x = w.Traps.items[s];
                traps.Add(new JObject { ["kind"] = t.Traps[x.Kind].Name, ["from"] = new JArray(x.From.x, x.From.y), ["to"] = new JArray(x.To.x, x.To.y) });
            }
            // 22 Nov (bot-rules, his "look at the lanes of belt and towers I make"): every belt piece, from and to, for the pictures
            var belts = new JArray();
            for (int p = 0; p < w.BeltPieces.High; p++)
            {
                if (!w.BeltPieces.IsAlive(p)) continue;
                var q = w.BeltPieces.Items[p];
                belts.Add(new JArray(q.From.x, q.From.y, q.To.x, q.To.y));
            }
            float hx = 0, hy = 0;
            for (int s = 0; s < w.Units.High; s++)
                if (w.Units.IsAlive(s) && t.Units[w.Units.Kind[s]].Name == "hero") { hx = w.Units.X[s]; hy = w.Units.Y[s]; }
            return new JObject { ["night"] = sim.State.Clock.Day, ["level"] = sim.State.Hearthfire.Level,
                                 ["fire"] = new JArray(sim.State.Hearthfire.Pos.x, sim.State.Hearthfire.Pos.y), ["hero"] = new JArray(hx, hy),
                                 ["towers"] = towers, ["walls"] = walls, ["traps"] = traps, ["others"] = others, ["belts"] = belts, ["pile"] = Pile(sim) };
        }

        static JObject Pile(Hollowtide.Game.Sim sim)
        {
            var o = new JObject(); var st = sim.State;
            for (int i = 0; i < st.PileByItem.Length; i++) if (st.PileByItem[i] > 0) o[st.ItemName(i)] = st.PileByItem[i];
            return o;
        }

        static readonly Dictionary<string, string> Ammo = new() { ["arrow_tower"] = "stone_arrow", ["volley_tower"] = "arrow_bundle", ["ballista_mast"] = "arrow_bundle" };
        static readonly Dictionary<string, string> FocusOf = new() { ["arrow_tower"] = "ranged", ["volley_tower"] = "lowest_hp", ["ballista_mast"] = "strongest", ["catapult"] = "boss", ["tesla_tower"] = "flyers" };

        static Vec2 V(JToken a) => new Vec2((float)a[0], (float)a[1]);

        /// <summary>
        /// Lays a base layout (his-bases format: "level", "walls" with gates, "traps", "towers" with x, y or "near", "others") on the
        /// game: build anywhere, the core's level, a full pile, by day; each wall stepped up one material at a time; towers, others, the
        /// frames risen, the towers' upgrades, then the gates. What was refused goes into notes. Night and the sight mode use it.
        /// </summary>
        public static List<(int id, string kind, int level)> BuildLayout(Hollowtide.Game.Sim sim, JObject L, List<string> notes)
        {
            var t = sim.Content.Tables; var w = sim.World;
            void Do(Command c, string what) { var r = sim.Apply(c); if (!r.Ok) notes.Add($"{what}: {r}"); }
            Do(new DebugBuildRadius(0), "build anywhere");
            Do(new DebugSetCoreLevel((int)L["level"]), "core level");
            foreach (var item in new[] { "wood", "plank", "stone", "block", "iron", "coal", "copper", "stone_arrow", "arrow_bundle", "iron_arrow" })
                Do(new DebugGive(item, 100000), "give " + item);
            Do(new DebugSetPhase("day"), "day");
            // Walls: each piece as laid; a gate piece is laid as its own wall first, then made a gate (rules 62).
            var gateAt = new List<(Vec2 mid, string kind)>();
            foreach (var p in L["walls"])
            {
                string kind = (string)p["kind"];
                string baseKind = kind.StartsWith("gate") ? (kind == "gate" ? "palisade" : kind.Substring(5)) : kind;
                // A wall goes up one step at a time (palisade, plank, stone, reinforced): over a lower wall each step in turn.
                var stepUp = new[] { "palisade", "plank", "stone", "reinforced" };
                int top = Array.IndexOf(stepUp, baseKind);
                var wr0 = sim.Apply(new PlaceWall(V(p["from"]), V(p["to"]), baseKind));
                if (!wr0.Ok && top > 0 && wr0.ToString().Contains("one_step"))
                    for (int k = 1; k <= top; k++) sim.Apply(new PlaceWall(V(p["from"]), V(p["to"]), stepUp[k]));
                else if (!wr0.Ok) notes.Add($"wall {kind}: {wr0}");
                if (kind.StartsWith("gate")) gateAt.Add(((V(p["from"]) + V(p["to"])) * 0.5f, kind));
            }
            foreach (var p in L["traps"]) Do(new PlaceTrap((string)p["kind"], V(p["from"]), V(p["to"])), "trap");
            var towerIds = new List<(int id, string kind, int level)>();
            foreach (var p in L["towers"])
            {
                Result r;
                if (p["near"] != null)
                {
                    // 19 Nov night (design): an extended base's added tower has no spot of his; the first free spot spiralling out from "near".
                    var at = V(p["near"]); r = null;
                    for (int ring = 0; ring <= 12 && (r == null || !r.Ok); ring += 2)
                        for (int k = 0; k < Math.Max(1, ring * 4) && (r == null || !r.Ok); k++)
                        {
                            double a = 2 * Math.PI * k / Math.Max(1, ring * 4);
                            r = sim.Apply(new PlaceBuilding((string)p["kind"], new Vec2(at.x + ring * (float)Math.Cos(a), at.y + ring * (float)Math.Sin(a)), 0));
                        }
                }
                else r = sim.Apply(new PlaceBuilding((string)p["kind"], new Vec2((float)p["x"], (float)p["y"]), (int)p["rot"]));
                if (!r.Ok) { notes.Add($"tower {p["kind"]} at {p["x"] ?? p["near"]}: {r}"); continue; }
                towerIds.Add((r.Id, (string)p["kind"], (int)p["level"]));
            }
            int othersBuilt = 0;
            foreach (var p in L["others"] ?? new JArray())
                if (sim.Apply(new PlaceBuilding((string)p["kind"], new Vec2((float)p["x"], (float)p["y"]), (int)p["rot"])).Ok) othersBuilt++;
            notes.Add($"other buildings placed {othersBuilt} of {(L["others"] ?? new JArray()).Count()}");
            for (int i = 0; i < 20 * 30; i++) sim.Tick();   // frames rise
            foreach (var (id, kind, level) in towerIds) for (int l = 0; l < level; l++) Do(new UpgradeBuilding(id), "upgrade " + kind);
            // Gates: one MakeGate per gate, on the wall piece nearest its middle (a gate grows three pieces along its line).
            var madeNear = new List<Vec2>();
            foreach (var (mid, kind) in gateAt)
            {
                if (madeNear.Any(m => Vec2.Dist(m, mid) < 2.5f)) continue;
                int best = -1; float bd = 9;
                for (int s = 0; s < w.Walls.High; s++)
                    if (w.Walls.IsAlive(s)) { float d = Vec2.Dist((w.Walls.items[s].From + w.Walls.items[s].To) * 0.5f, mid); if (d < bd) { bd = d; best = s; } }
                if (best >= 0) { Do(new MakeGate(w.Walls.IdOf(best)), "gate"); madeNear.Add(mid); }
            }
            for (int i = 0; i < 20 * 10; i++) sim.Tick();
            return towerIds;
        }

        /// <summary>
        /// style-night map layout wave [--rules N] [--film folder]. 22 Nov (card enemy-stuck, asked by core and shift-audit): --rules plays
        /// at an older rules level (a before and after of a rules change); --film writes the night as a film with index.json in the
        /// plan-films format, so his Replays plays it; the last line is the rules' stuck watch (World.Stuck), "stuck: none" when no monster
        /// stood 20 s with its way open.
        /// </summary>
        public static int Night(string content, string mapFile, string layoutFile, string waveFile, string[]? args = null)
        {
            args ??= new string[0];
            string? Opt(string name) { int i = Array.IndexOf(args, name); return i >= 0 && i + 1 < args.Length ? args[i + 1] : null; }
            int rules = int.Parse(Opt("--rules") ?? "0");
            string? filmDir = Opt("--film");
            var map = MapData.FromFile(mapFile);
            var sim = Hollowtide.Game.Sim.Create(map, ContentSet.FromDirectory(content), 1, new SimOptions { CrowdSpacingScale = 1f, IgnoreFog = true, Rules = rules });
            var L = JObject.Parse(File.ReadAllText(layoutFile));
            var t = sim.Content.Tables; var w = sim.World;
            var notes = new List<string>();
            void Do(Command c, string what) { var r = sim.Apply(c); if (!r.Ok) notes.Add($"{what}: {r}"); }
            if (Environment.GetEnvironmentVariable("STYLE_NO_TOWERS") == "1") L["towers"] = new JArray();   // FTT-333: soldiers alone, the walls as he built them
            var towerIds = BuildLayout(sim, L, notes);
            foreach (var g in towerIds.GroupBy(x => x.kind))
                if (FocusOf.TryGetValue(g.Key, out var rule)) Do(new SetFocus(g.Select(x => x.id).ToList(), rule), "focus " + g.Key);
            Do(new DebugKeepHoppers(Environment.GetEnvironmentVariable("STYLE_AMMO") ?? "stone_arrow"), "keep the towers full");   // 19 Nov: STYLE_AMMO=wood judges an opening fed wood   // sim 4fd386b5: every tower that takes stone arrows topped up each second
            // The hero by his towers, shooting archers first (DebugHeroGuard replaces this walk when sim lands it).
            Vec2 guard = towerIds.Count > 0 ? new Vec2(0, 0) : V(L["hero"]);
            if (towerIds.Count > 0)
            {
                float sx = 0, sy = 0;
                foreach (var (id, _, _) in towerIds) { w.Buildings.TryResolve(id, out int s); sx += w.Buildings.Items[s].Pos.x; sy += w.Buildings.Items[s].Pos.y; }
                guard = new Vec2(sx / towerIds.Count, sy / towerIds.Count);
            }
            int hero = -1;
            for (int s = 0; s < w.Units.High; s++) if (w.Units.IsAlive(s) && t.Units[w.Units.Kind[s]].Name == "hero") hero = w.Units.IdOf(s);
            if (hero > 0) Do(new DebugHeroGuard(guard, 6f, "ranged"), "hero guard");   // sim 4fd386b5: by the towers with his bow, archers first, back within 6 m
            // 27 Nov, FTT-333 (card barracks-balance): STYLE_BARRACKS=max|<n> lays that many barracks (as many as the fire's level allows for
            // max) and rolls the day on until their garrisons are made; STYLE_FISH=<fish a minute in all, default 40: four fishing machines on
            // the pond at 10 a minute> comes in through the barracks' door as a belt would bring it; STYLE_NO_TOWERS=1 lays the base with no tower.
            var barracksIds = Environment.GetEnvironmentVariable("STYLE_BARRACKS") is string bsel && bsel.Length > 0 ? LayBarracks(sim, bsel, notes) : new List<int>();
            if (barracksIds.Count > 0) Console.WriteLine(PreRoll(sim, barracksIds));
            var wr = sim.Apply(new SetNightWave(sim.State.Clock.Day, File.ReadAllText(waveFile)));
            if (!wr.Ok) { Console.WriteLine("wave refused: " + wr); return 1; }

            int walls0 = 0; for (int s = 0; s < w.Walls.High; s++) if (w.Walls.IsAlive(s)) walls0++;
            int towers0 = Towers(sim);
            Console.WriteLine($"built: {towers0} towers of {L["towers"].Count()}, {walls0} wall pieces of {L["walls"].Count()}, level {sim.State.Hearthfire.Level}; refused {notes.Count}" +
                              (notes.Count > 0 ? ": " + string.Join("; ", notes.GroupBy(x => x).Select(g => $"{g.Key} x{g.Count()}")) : ""));
            Do(new NightTrials(true), "night trials (the lost night's margin)");
            Do(new DebugSetPhase("night"), "night");
            if (Environment.GetEnvironmentVariable("STYLE_BARRACKS") != null) { Do(new NightTrials(false), "tally off"); Do(new NightTrials(true), "tally on, counted from the night's start (FTT-333: the soldiers' share)"); }   // switched on mid night, the tally begins now
            if (Environment.GetEnvironmentVariable("STYLE_DEBUG") != null)
                for (int tk = 0; tk < 20 * 40; tk++) { sim.Tick(); if (tk % 400 == 399) foreach (var (id, kind, _) in towerIds) { w.Buildings.TryResolve(id, out int s); var x = w.Buildings.Items[s]; Console.WriteLine($"  {kind} {id} at {x.Pos.x},{x.Pos.y} m{x.Material} rising {x.Rising} wrecked {x.Wrecked} ammo {x.Ammo} stock {x.StockTotal} hold {x.HoldFire} idle {x.Idle} light {x.LightReason} focus {x.FocusFirst}"); } }
            var fire = sim.State.Hearthfire.Pos;
            float fireMin = sim.State.Hearthfire.Hp; int wallsLost = 0, nightStart = -1, end = -1; bool lost = false;
            string near = "";
            // 19 Nov (content, archer reach): who shoots, under a dome or in the open, and how many archers die before a shot
            var domed = new HashSet<int>(); var shotOpen = new HashSet<int>(); var shotDomed = new HashSet<int>();
            int openShots = 0, domedShots = 0, archersDied = 0, diedUnshot = 0; float openDmg = 0, domedDmg = 0;
            int archerKind = t.FindEnemy("bone_archer");
            // 19 Nov evening (content, tower prices from measurement): damage each tower kind deals, by enemy class, with STYLE_DAMAGE
            var kindOf = new Dictionary<int, string>(); foreach (var x in towerIds) kindOf[x.id] = x.kind;
            var dealt = new SortedDictionary<string, SortedDictionary<string, float>>();
            Hollowtide.View.FilmWriter? filmWriter = null; Hollowtide.View.SnapshotFiller? filler = null; Hollowtide.Bridge.RenderSnapshot? snap = null;
            string filmId = Path.GetFileNameWithoutExtension(layoutFile) + "-" + Path.GetFileNameWithoutExtension(waveFile) + (rules > 0 ? "-rules" + rules : "");
            int filmStart = sim.TickCount;
            if (filmDir != null)
            {
                Directory.CreateDirectory(filmDir);
                var files = new List<(string, string)>();
                foreach (var f in Directory.GetFiles(content, "*.json")) files.Add((Path.GetFileName(f), File.ReadAllText(f)));
                string mapName = Path.GetFileNameWithoutExtension(mapFile);
                files.Add(("maps/" + mapName + ".json", File.ReadAllText(mapFile)));
                var dict = files.ToDictionary(x => x.Item1, x => x.Item2);
                snap = new Hollowtide.Bridge.RenderSnapshot(Hollowtide.Bridge.Caps.FromLimits(dict, false));
                filler = new Hollowtide.View.SnapshotFiller(sim);
                var mapView = new Hollowtide.Bridge.MapView();
                Hollowtide.View.MapFill.Fill(mapView, sim, map, File.ReadAllText(mapFile));
                var meta = new JObject { ["personality"] = "style-night", ["map"] = mapName, ["seed"] = 1, ["dials"] = Path.GetFileName(layoutFile), ["bot_version"] = "style-night", ["sim"] = SimBuild.Commit }.ToString(Newtonsoft.Json.Formatting.None);
                filmWriter = new Hollowtide.View.FilmWriter(Path.Combine(filmDir, filmId + ".film"), meta, files, mapView);
                filler.Fill(snap); filmWriter.Frame(sim.TickCount, snap);
            }
            float fishOwed = 0f;
            for (int tk = 1; tk <= 600 * 20; tk++)
            {
                var tickEvents = sim.Tick();
                if (barracksIds.Count > 0) FeedBarracks(sim, barracksIds, tk, ref fishOwed);
                if (filmWriter != null) { filmWriter.Events(tickEvents); if (sim.TickCount % 4 == 0) { filler!.Fill(snap!); filmWriter.Frame(sim.TickCount, snap!); } }
                foreach (var e in tickEvents)
                {
                    if (e.Type == (int)EventType.Hit && kindOf.TryGetValue(e.Other, out var tkName))
                    {
                        int es = Ids.Slot(e.Id);
                        string cls = es < w.Enemies.High && w.Enemies.kind[es] < t.Enemies.Count && t.Enemies[w.Enemies.kind[es]].Class >= 0 ? t.EnemyClasses[t.Enemies[w.Enemies.kind[es]].Class] : "other";
                        if (!dealt.TryGetValue(tkName, out var row)) dealt[tkName] = row = new SortedDictionary<string, float>();
                        row[cls] = row.GetValueOrDefault(cls) + e.Amount;
                    }
                    if (e.Type == (int)EventType.WallDestroyed) wallsLost++;
                    if (e.Type == (int)EventType.HearthfireOut || e.Type == (int)EventType.RunLost) lost = true;
                    if (e.Type == (int)EventType.Sheltered) domed.Add(e.Id);
                    if (e.Type == (int)EventType.Unsheltered) domed.Remove(e.Id);
                    if ((e.Type == (int)EventType.EnemyShot || e.Type == (int)EventType.FireArrow) && e.Kind == archerKind)
                    {
                        if (domed.Contains(e.Id)) { domedShots++; domedDmg += e.Amount; shotDomed.Add(e.Id); } else { openShots++; openDmg += e.Amount; shotOpen.Add(e.Id); }
                    }
                    if (e.Type == (int)EventType.Died && e.Other == 1 && e.Kind == archerKind) { archersDied++; if (!shotOpen.Contains(e.Id) && !shotDomed.Contains(e.Id)) diedUnshot++; }
                }
                fireMin = Math.Min(fireMin, sim.State.Hearthfire.Hp);
                if (nightStart < 0 && sim.State.Clock.Phase == Phase.Night) nightStart = tk;
                if (sim.State.Hearthfire.Hp <= 0) lost = true;   // with night trials on, a lost night waits for a retry instead of ending
                if (lost) { near = Near(sim, fire, 15f); end = tk; break; }
                if (nightStart >= 0 && sim.State.Clock.Phase != Phase.Night && sim.State.Clock.Phase != Phase.Dusk) { end = tk; break; }
            }
            if (Environment.GetEnvironmentVariable("STYLE_DAMAGE") != null)
                foreach (var kv in dealt)
                {
                    int n = towerIds.Count(x => x.kind == kv.Key);
                    Console.WriteLine($"damage {kv.Key} x{n}: " + string.Join(", ", kv.Value.Select(c => $"{c.Key} {c.Value:0}")) + $"; per tower {kv.Value.Values.Sum() / Math.Max(1, n):0}");
                }
            int left = 0; float leftHp = 0;
            for (int s = 0; s < w.Enemies.High; s++) if (w.Enemies.IsAlive(s)) { left++; leftHp += w.Enemies.Hp[s]; }
            if (Environment.GetEnvironmentVariable("STYLE_SURVIVORS") != null)   // 19 Nov night (sim): every enemy left, where and doing what
                for (int s = 0; s < w.Enemies.High; s++)
                {
                    if (!w.Enemies.IsAlive(s)) continue;
                    var p = new Vec2(w.Enemies.X[s], w.Enemies.Y[s]);
                    float nb = 1e9f; string nbk = ""; for (int b = 0; b < w.Buildings.High; b++) if (w.Buildings.IsAlive(b)) { float d = Vec2.Dist(p, w.Buildings.Items[b].Pos); if (d < nb) { nb = d; nbk = t.Buildings[w.Buildings.Items[b].Kind].Name; } }
                    float nw = 1e9f; for (int q = 0; q < w.Walls.High; q++) if (w.Walls.IsAlive(q)) nw = Math.Min(nw, Vec2.Dist(p, World.ClosestOnSegment(p, w.Walls.Items[q].From, w.Walls.Items[q].To)));
                    int c = w.Grid.CellOf(p);
                    Console.WriteLine($"  left: {t.Enemies[w.Enemies.Kind[s]].Name} at ({p.x:0.0},{p.y:0.0}) state {w.Enemies.State[s]}, nearest building {nbk} {nb:0.0} m, nearest wall {nw:0.0} m, road {w.FieldFor(w.Enemies.Kind[s]).dist[c]}, soil {w.OnDeadSoil(p)}");
                }
            string res = lost ? "FIRE OUT" : end > 0 ? "dawn" : "cut at 600 s";
            Console.WriteLine($"result: {res}; fire lowest {fireMin:0} of {sim.State.Hearthfire.MaxHp:0}; walls lost {wallsLost} of {walls0}; towers {towers0} then {Towers(sim)}; " +
                              $"enemies left {left} ({leftHp:0} life)" + (lost ? $"; near the fire when it fell: {near}" : ""));
            // the night's counts close when it ends (dawn or a defeat): a few more ticks if the loop left a tick early
            if (Environment.GetEnvironmentVariable("STYLE_BARRACKS") != null) for (int more = 0; more < 20 * 120 && sim.State.NightResult == null; more++) sim.Tick();
            if (Environment.GetEnvironmentVariable("STYLE_BARRACKS") != null && sim.State.NightResult is NightResult night)   // also with 0 barracks: the baseline night
            {
                float all = night.DamageBySoldiers + night.DamageByTowers + night.DamageByHero;
                Console.WriteLine($"balance: life taken off by soldiers {night.DamageBySoldiers:0}, towers {night.DamageByTowers:0}, hero {night.DamageByHero:0}" +
                                  (all > 0 ? $"; soldiers' share {100 * night.DamageBySoldiers / all:0}% of those three" : "") +
                                  $"; fire {sim.State.Hearthfire.Hp:0} of {sim.State.Hearthfire.MaxHp:0} at the end; {Garrison(sim, barracksIds)}");
            }
            else if (Environment.GetEnvironmentVariable("STYLE_BARRACKS") != null) Console.WriteLine($"balance: the night's counts did not close (phase {sim.State.Clock.Phase}, day {sim.State.Clock.Day})");
            { float hp = 0, max = 0, low = 1f; int hurt = 0; for (int q = 0; q < w.Walls.High; q++) if (w.Walls.IsAlive(q)) { var x = w.Walls.Items[q]; hp += x.Hp; max += x.MaxHp; if (x.Hp < x.MaxHp) hurt++; low = Math.Min(low, x.Hp / Math.Max(1f, x.MaxHp)); }
              Console.WriteLine($"walls: {(max > 0 ? 100 * hp / max : 0):0}% life left in all, {hurt} pieces hurt, the weakest at {100 * low:0}%"); }   // 19 Nov: how hurt the wall ends
            Console.WriteLine($"archers: open {openShots} shots by {shotOpen.Count} ({openDmg:0} damage); under a dome {domedShots} shots by {shotDomed.Count} ({domedDmg:0} damage); died {archersDied}, {diedUnshot} before any shot");
            var nr = sim.State.NightResult;
            if (lost && nr != null)
                Console.WriteLine("margin: fire damage by " + string.Join(", ", nr.FireDamageBy.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value:0}")) +
                                  "; last 10 s " + string.Join(", ", nr.FireDamageLast.OrderByDescending(kv => kv.Value).Select(kv => $"{kv.Key} {kv.Value:0}")) +
                                  "; near at the fall " + string.Join(", ", nr.NearFireAtFall.Select(x => $"{x.Kind} {x.Count} ({x.LifeLeft:0} of {x.LifeFull:0} life)")));
            if (filmWriter != null)
            {
                filler!.Fill(snap!); filmWriter.Frame(sim.TickCount, snap!); filmWriter.Dispose();
                long bytes = new FileInfo(Path.Combine(filmDir!, filmId + ".film")).Length;
                var entry = new JObject
                {
                    ["id"] = filmId, ["file"] = filmId + ".film", ["personality"] = "style-night", ["map"] = Path.GetFileNameWithoutExtension(mapFile), ["seed"] = 1,
                    ["dials"] = Path.GetFileName(layoutFile), ["bot_version"] = "style-night", ["result"] = lost ? "lost" : "won", ["last_night"] = sim.State.Clock.Day,
                    ["lowest_core_pct"] = 100f * fireMin / Math.Max(1f, sim.State.Hearthfire.MaxHp), ["why"] = $"one night: {Path.GetFileName(waveFile)} on {Path.GetFileName(layoutFile)}" + (rules > 0 ? $" at rules {rules}" : ""),
                    ["ticks"] = sim.TickCount, ["end_tick"] = sim.TickCount, ["hash"] = sim.Hash().ToString("x16"), ["sim"] = SimBuild.Commit, ["content"] = "live", ["bytes"] = bytes,
                    ["marks"] = new JArray($"{filmStart}:dusk:the night begins", $"{sim.TickCount}:end:{(lost ? "the fire goes out" : "the end")}"),
                };
                // the folder's index lists every film in it (a before and after made one after the other both show)
                var idx = Path.Combine(filmDir!, "index.json");
                var list = File.Exists(idx) ? JArray.Parse(File.ReadAllText(idx)) : new JArray();
                foreach (var old2 in list.Where(x => (string?)x["id"] == filmId).ToList()) old2.Remove();
                list.Add(entry);
                File.WriteAllText(idx, list.ToString() + "\n");
                Console.WriteLine($"film: {Path.Combine(filmDir!, filmId + ".film")} ({bytes / 1048576.0:0.0} MB), listed in {idx}");
            }
            Console.WriteLine("stuck: " + (w.Stuck.Count == 0 ? "none" : string.Join("; ", w.Stuck.Select(x => $"tick {x.Tick} {t.Enemies[x.Kind].Name} {x.EnemyId} at ({x.Pos.x:0.#},{x.Pos.y:0.#})"))));
            return 0;
        }

        /// <summary>FTT-333: lays barracks round the fire, as many as asked ("max": as many as the fire's level allows), each the first free spot that passes the rules' own check.</summary>
        static List<int> LayBarracks(Hollowtide.Game.Sim sim, string how, List<string> notes)
        {
            int want = how == "max" ? 99 : int.Parse(how);
            var ids = new List<int>();
            foreach (var item in new[] { "wood", "plank", "block", "coal" }) sim.Apply(new DebugGive(item, 3000));
            var fire = sim.State.Hearthfire.Pos;
            float r0 = float.Parse(Environment.GetEnvironmentVariable("STYLE_BARRACKS_R") ?? "8", System.Globalization.CultureInfo.InvariantCulture);   // how far from the fire the first ring of spots lies: the player puts them where the fight is
            for (float r = r0; r <= r0 + 16f && ids.Count < want; r += 2f)
                for (int a = 0; a < 24 && ids.Count < want; a++)
                {
                    double ang = a * Math.PI / 12;
                    var at = sim.SnapBuilding(new Vec2(fire.x + (float)Math.Cos(ang) * r, fire.y + (float)Math.Sin(ang) * r), 3);
                    if (!sim.Check(new PlaceBuilding("barracks", at, 0)).Ok) continue;
                    var res = sim.Apply(new PlaceBuilding("barracks", at, 0));
                    if (res.Ok) ids.Add(res.Id);
                }
            if (ids.Count < want && how != "max") notes.Add($"barracks: asked {want}, the rules gave room for {ids.Count}");
            return ids;
        }

        /// <summary>FTT-333: wood and coal into each hopper as a belt would, then the clock on until every garrison is made (the day's length is the limit).</summary>
        static string PreRoll(Hollowtide.Game.Sim sim, List<int> ids)
        {
            var t = sim.Content.Tables;
            int ticks = 0;
            for (; ticks < 170 * 20; ticks++)
            {
                if (ticks % 20 == 0) foreach (var id in ids) foreach (var item in new[] { "wood", "coal" }) while (Feed(sim, id, item)) { }
                sim.Tick();
                if (ticks % 20 == 0 && sim.State.Clock.Phase != Phase.Day) break;
                if (ticks % 100 == 99 && ids.All(id => Full(sim, id))) break;
            }
            return $"barracks: {ids.Count} laid, rolled {ticks / 20} s of day; {Garrison(sim, ids)}";
        }

        static bool Full(Hollowtide.Game.Sim sim, int id)
        {
            var t = sim.Content.Tables; var w = sim.World;
            w.Buildings.TryResolve(id, out int s);
            var k = t.Buildings[w.Buildings.Items[s].Kind];
            for (int r = 0; r < k.Recipes.Length; r++) if (k.Recipes[r].Max > 0 && k.Recipes[r].FromLevel <= sim.State.Hearthfire.Level && w.GarrisonAlive(id, k.Recipes[r].UnitKind) < k.Recipes[r].Max) return false;
            return true;
        }

        static bool Feed(Hollowtide.Game.Sim sim, int id, string item)
        {
            var w = sim.World;
            if (!w.Buildings.TryResolve(id, out int s)) return false;
            int it = sim.Content.Tables.Items.Find(item);
            return it >= 0 && w.Insert(ref w.Buildings.items[s], it, new EventBuffer(8));
        }

        /// <summary>Each second the hoppers are topped up with wood and coal; the fish come in at the STYLE_FISH rate (in all, spread over the barracks).</summary>
        static void FeedBarracks(Hollowtide.Game.Sim sim, List<int> ids, int tk, ref float fishOwed)
        {
            if (tk % 20 == 0) foreach (var id in ids) foreach (var item in new[] { "wood", "coal" }) while (Feed(sim, id, item)) { }
            float perMinute = float.Parse(Environment.GetEnvironmentVariable("STYLE_FISH") ?? "40", System.Globalization.CultureInfo.InvariantCulture);
            fishOwed += perMinute / (60f * 20f);
            while (fishOwed >= 1f)
            {
                fishOwed -= 1f;
                var id = ids[tk % ids.Count];
                Feed(sim, id, "fish");
            }
        }

        /// <summary>The soldiers made, per kind, over every barracks laid.</summary>
        static string Garrison(Hollowtide.Game.Sim sim, List<int> ids)
        {
            var t = sim.Content.Tables; var w = sim.World;
            var by = new List<string>();
            foreach (var unit in new[] { "warrior", "archer", "pyromancer" })
            {
                int k = t.FindUnit(unit);
                if (k < 0) continue;
                by.Add($"{unit} {ids.Sum(id => w.GarrisonAlive(id, k))}");
            }
            return $"soldiers alive in {ids.Count} barracks: " + string.Join(", ", by);
        }

        static string Near(Hollowtide.Game.Sim sim, Vec2 at, float radius)
        {
            var w = sim.World; var t = sim.Content.Tables;
            var by = new SortedDictionary<string, (int n, float hp)>();
            for (int s = 0; s < w.Enemies.High; s++)
            {
                if (!w.Enemies.IsAlive(s) || Vec2.Dist(new Vec2(w.Enemies.X[s], w.Enemies.Y[s]), at) > radius) continue;
                string k = t.Enemies[w.Enemies.Kind[s]].Name;
                var v = by.GetValueOrDefault(k);
                by[k] = (v.n + 1, v.hp + w.Enemies.Hp[s]);
            }
            return by.Count == 0 ? "nothing within 15 m" : string.Join(", ", by.Select(kv => $"{kv.Key} {kv.Value.n} ({kv.Value.hp:0} life)")) + $"; total {by.Sum(kv => kv.Value.hp):0} life";
        }

        static int Towers(Hollowtide.Game.Sim sim)
        {
            int n = 0; var w = sim.World; var t = sim.Content.Tables;
            for (int b = 0; b < w.Buildings.High; b++) if (w.Buildings.IsAlive(b) && t.Buildings[w.Buildings.Items[b].Kind].Role == BuildingRole.Tower && !w.Buildings.Items[b].Wrecked) n++;
            return n;
        }
    }
}
