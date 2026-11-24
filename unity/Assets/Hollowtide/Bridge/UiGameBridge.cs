using System;
using System.Collections.Generic;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // The UI's door into the game (IUiGame, defined by shift-ui in UI/Scripts/UiModel.cs).
    // Refresh() fills the UI's state in place from the current snapshot once per frame; Send passes
    // a command to the sim through the runner and calls back on the main thread with the answer.
    // The class is split by job into partial files: UiGameBridge.Runs.cs, .Picks.cs, .Frame.cs and .Catalog.cs; this file holds the
    // questions the screens ask of the game and their cached answers.
    public sealed partial class UiGameBridge : IUiGame
    {
        readonly SimRunner runner;
        public UiState State { get; } = new UiState();

        // The one bridge of the running game, for the world renderers (socket notches).
        public static UiGameBridge Current { get; private set; }

        public UiGameBridge(SimRunner runner)
        {
            Current = this;
            this.runner = runner;
            checks = new AskedCache<string, UiResult>(runner, 512);
            sockets = new AskedCache<int, List<UiSocket>>(runner, 256);
            links = new AskedCache<int, List<UiPieceLink>>(runner, 256);
            stats = new AskedCache<int, UiBuildingStats>(runner, 64);
            enemyCards = new AskedCache<int, UiEnemyCard>(runner, 64);
            kindCards = new AskedCache<int, UiEnemyCard>(runner, 64);
            pointRoutes = new AskedCache<(int, int, int, int), (bool ok, string reason, List<Vector2> points, bool reversed)>(runner, 512);
            routes = new AskedCache<long, (bool ok, string reason, List<Vector2> points)>(runner, 256);
            sideRoutes = new AskedCache<(int, int, int, int), (bool ok, string reason, List<Vector2> points)>(runner, 512);
            portRoutes = new AskedCache<(int, int, int, int, int), (bool ok, string reason, List<Vector2> points)>(runner, 512);
            ports = new AskedCache<(int, bool), List<UiPort>>(runner, 64);
            FillStatic();
        }

        void FillStatic()
        {
            State.nodes.Clear(); State.rifts.Clear(); State.buildings.Clear(); State.belts.Clear();
            nodeSig = 0;
            State.enemyCount = 0; State.unitCount = 0;
            State.advice = null;   // a new run: nothing fired yet
            var map = runner.Map;
            foreach (var n in map.Nodes)
                State.nodes.Add(new UiNode { id = n.SimId != 0 ? n.SimId : State.nodes.Count + 1, kind = n.Kind, pos = new Vector2(n.X, n.Y), radius = n.Radius, remaining = n.Amount });
            for (int i = 0; i < map.Rifts.Count; i++)
            {
                var opens = (runner.Sim as RealSim)?.RiftOpensNight;
                State.rifts.Add(new UiRift { id = i + 1, pos = new Vector2(map.Rifts[i].x, map.Rifts[i].y), opensNight = opens != null && i < opens.Count ? opens[i] : 0 });   // ui 9fb67bc
            }
            FillLoaded();
        }

        // The building kinds this run loaded (the sim's State.LoadedBuildings): the bar shows only
        // buttons for these, so no button can name a kind the game does not have.
        void FillLoaded()
        {
            ammoByKind.Clear();   // a new run may load other kinds
            outpostKind = (runner?.Sim as RealSim)?.Sim?.Content.OutpostKind ?? -1;
            if (Catalog == null || runner.Sim == null) return;
            Catalog.loaded.Clear();
            foreach (var n in runner.Sim.BuildingNames) Catalog.loaded.Add(n);
            Catalog.loadedVersion++;
            // Sizes on the ghost come from the sim's own tables: ring patches applied, in world units.
            if (runner.Sim is RealSim real)
            {
                var tables = real.Sim.Content.Tables;
                foreach (var row in Catalog.rows)
                {
                    int k = tables.FindBuilding(row.kind);
                    if (k < 0)
                    {
                        if (row.kind == Hollowtide.Game.Catalog.BeltId) row.buildSeconds = tables.Belt.BuildSeconds;
                        else foreach (var w in tables.Walls) if (w.Name == row.kind) row.buildSeconds = w.BuildSeconds;
                        continue;
                    }
                    var b = tables.Buildings[k];
                    row.size = b.Size; row.range = b.Range; row.minRange = b.MinRange; row.sight = b.RevealRadius; row.workRadius = b.WorkRadius; row.buildSeconds = b.BuildSeconds;
                    // The sides belts go in and out, as Sides bits at rotation 0: the sim's own rule (a row with no
                    // "in"/"out" gets its kind's default), not the raw -1 for unset.
                    row.inSides = Hollowtide.Core.World.InSidesFor(b); row.outSides = Hollowtide.Core.World.OutSidesFor(b);
                }
            }
        }

        // The outpost's kind number in this run (the rules' own GameContent.OutpostKind), -1 when the run has none or is a stand-in.
        int outpostKind = -1;

        // An instant answer is only safe when the sim is not ticking on another thread (the web build).
        // On desktop the ghost stays neutral and the real answer comes with Send.
        // The ghost's green or red. On the main thread (web) the sim answers at once. On the sim
        // thread (desktop) the question is queued and answered between ticks; the answer is cached by
        // the command's content (kind and snapped position), so the ghost turns green or red within a
        // frame or two of the mouse settling. An answer older than half a second is asked again in the
        // background while the old one is still shown. False only until the first answer arrives.
        // For proof runs (groupshake): how many placement answers are kept, how often the cache had to trim, and the questions asked.
        public string CheckCacheStats => $"{checks.Count} answers kept, trimmed {checks.Trims} times, {checkAsks} questions asked, {newKeys} new";
        int checkAsks, newKeys;
        // The last new questions (a key never answered before), for a proof run to name who asks a stream of new ones.
        public readonly Queue<string> NewKeys = new Queue<string>();

        public bool TryCheck(UiCommand command, out UiResult result)
        {
            result = default;
            if (runner.Sim == null || command == null) return false;
            if (!runner.IsThreaded)
            {
                if (runner.Sim is RealSim direct) { result = direct.CheckFull(command); return true; }
                bool ok = runner.Sim.Check(command, out var reason);
                result = new UiResult { ok = ok, reason = reason };
                return true;
            }
            string key = KeyOf(command);
            bool have = checks.Get(key, out var hit, out bool askNow);
            if (askNow && !checks.Last(key, out _))
            {
                newKeys++;
                NewKeys.Enqueue(key.Length > 160 ? key.Substring(0, 160) : key);
                while (NewKeys.Count > 12) NewKeys.Dequeue();
            }
            if (askNow)
            {
                checkAsks++;
                // The full check (a wall's plan and cost with it) for any real sim; a plain check otherwise.
                if (runner.Sim is RealSim real) checks.Ask<UiResult>(key, () => real.CheckFull(command), full => full);
                else
                {
                    var plain = runner.Sim;
                    checks.Ask<UiResult>(key, () => { bool ok = plain.Check(command, out var reason); return new UiResult { ok = ok, reason = reason }; }, full => full);
                }
            }
            result = hit;
            return have;
        }
        // Sockets and belt routes for the UI, cached and asked again in the background every half
        // second, like the placement check. False only until the first answer arrives.
        public bool TrySockets(int buildingId, List<UiSocket> into)
        {
            into.Clear();
            if (!(runner.Sim is RealSim real)) return false;
            bool have = sockets.Get(buildingId, out var hit, out bool askNow);
            if (askNow)
                sockets.Ask<List<(Vector2, int, bool, bool)>>(buildingId, () => real.SocketsOf(buildingId), list =>
                {
                    var copy = new List<UiSocket>();
                    foreach (var (pos, side, input, free) in list)
                        copy.Add(new UiSocket { pos = pos, angle = Hollowtide.UI.SideMath.SimToAngle(side), input = input, free = free });
                    return copy;
                });
            Asked[buildingId] = Time.unscaledTime;
            if (!have) return false;
            into.AddRange(hit);
            return true;
        }
        // The building card's numbers, asked of the sim thread and kept a moment like the sockets; false until the first answer.
        public bool TryBuildingStats(int buildingId, UiBuildingStats into)
        {
            if (!(runner.Sim is RealSim real) || into == null) return false;
            bool have = stats.Get(buildingId, out var hit, out bool askNow);
            if (askNow)
                stats.Ask<RealSim.CardAnswer>(buildingId, () => real.StatsOf(buildingId), answer =>
                {
                    if (answer == null) return null;
                    var ts = answer.Stats;
                    var made = new UiBuildingStats { isTower = answer.Tower, shotsPerMinute = ts.ShotsPerMinute, maxShotsPerMinute = ts.MaxShotsPerMinute, range = ts.Range, damagePerShot = ts.DamagePerShot };
                    made.cookingItem = answer.CookItem >= 0 ? Name(runner.Sim.ItemNames, answer.CookItem) : null;
                    made.cookingUnit = answer.CookUnit >= 0 ? Name(runner.Sim.UnitNames, answer.CookUnit) : null;
                    made.progress = answer.Progress; made.secondsLeft = answer.SecondsLeft;
                    foreach (var m in answer.Missing) made.missing[Name(runner.Sim.ItemNames, m.Item)] = m.Short;
                    foreach (var r in answer.Rates) made.rates.Add(new UiItemRate { item = Name(runner.Sim.ItemNames, r.Item), madePerMinute = r.MadePerMinute, neededPerMinute = r.NeededPerMinute, plainMadePerMinute = r.MadePerMinute / Mathf.Max(0.01f, answer.RateScale), ratedMadePerMinute = r.RatedMadePerMinute, ratedNeededPerMinute = r.RatedNeededPerMinute });   // 16 Nov, sim 4c0b10a: at full speed, shown first
                    // The ember tree on it (11 Nov): the techs that boost it, and the tower's numbers without them.
                    made.boosts.AddRange(answer.Boosts);
                    if (answer.Tower) { made.plainRange = ts.Range - answer.RangeAdd; made.plainShotsPerMinute = ts.ShotsPerMinute * answer.ReloadScale; }
                    // The maker card (sim ebdcc6b), mapped as agreed with ui: the stall is the building's, the queue stays empty.
                    foreach (var m in answer.Makes)
                    {
                        var slot = new UiMakeSlot { item = m.Item >= 0 ? Name(runner.Sim.ItemNames, m.Item) : null, unit = m.Unit >= 0 ? Name(runner.Sim.UnitNames, m.Unit) : null, progress = m.Progress, running = m.Running, queued = m.Queued };
                        if (m.ShortItem >= 0) { var sn = Name(runner.Sim.ItemNames, m.ShortItem); if (sn != null) slot.missing[sn] = m.ShortOfItem; }
                        made.making.Add(slot);
                    }
                    foreach (var k in answer.Ins) made.stocksIn.Add(new UiStock { item = Name(runner.Sim.ItemNames, k.Item), count = k.Count, cap = k.Cap });
                    foreach (var k in answer.Outs) made.stocksOut.Add(new UiStock { item = Name(runner.Sim.ItemNames, k.Item), count = k.Count, cap = k.Cap });
                    return made;
                });
            if (!have || hit == null) return false;
            into.rates.Clear();
            foreach (var r in hit.rates) into.rates.Add(new UiItemRate { item = r.item, madePerMinute = r.madePerMinute, neededPerMinute = r.neededPerMinute, plainMadePerMinute = r.plainMadePerMinute });
            into.boosts.Clear(); into.boosts.AddRange(hit.boosts);
            into.plainRange = hit.plainRange; into.plainShotsPerMinute = hit.plainShotsPerMinute;
            into.isTower = hit.isTower; into.shotsPerMinute = hit.shotsPerMinute; into.maxShotsPerMinute = hit.maxShotsPerMinute; into.range = hit.range; into.damagePerShot = hit.damagePerShot;
            into.cookingItem = hit.cookingItem; into.cookingUnit = hit.cookingUnit; into.progress = hit.progress; into.secondsLeft = hit.secondsLeft;
            into.missing.Clear();
            foreach (var m in hit.missing) into.missing[m.Key] = m.Value;
            into.making.Clear(); into.making.AddRange(hit.making);
            into.stocksIn.Clear(); into.stocksIn.AddRange(hit.stocksIn);
            into.stocksOut.Clear(); into.stocksOut.AddRange(hit.stocksOut);
            into.queue.Clear(); into.queueMax = 0;
            return true;
        }

        // The enemy card (sim 6baec9d): asked on the sim thread and cached like the building card; false until the first answer.
        public bool TryEnemyCard(int enemyId, UiEnemyCard into)
        {
            if (runner.Sim is FilmSource && into != null) return FilmEnemyCard(enemyId, into);
            if (!(runner.Sim is RealSim real) || into == null) return false;
            bool have = enemyCards.Get(enemyId, out var hit, out bool askNow);
            if (askNow) enemyCards.Ask<RealSim.EnemyAnswer>(enemyId, () => real.EnemyCardOf(enemyId), EnemyCardFrom);
            if (!have || hit == null) return false;
            CopyEnemyCard(hit, into);
            return true;
        }

        public bool TryEnemyKindCard(string kind, UiEnemyCard into)
        {
            var rules = runner.Sim is RealSim real ? real.Sim : runner.Sim is FilmSource film ? film.ContentSim : null;
            if (rules == null || into == null || kind == null) return false;
            int k = -1;
            var names = runner.Sim.EnemyNames;
            for (int i = 0; i < names.Count; i++) if (names[i] == kind) { k = i; break; }
            if (k < 0) return false;
            bool have = kindCards.Get(k, out var hit, out bool askNow);
            if (askNow) kindCards.Ask<RealSim.EnemyAnswer>(k, () => RealSim.KindCardOf(rules, k), EnemyCardFrom);
            if (!have || hit == null) return false;
            CopyEnemyCard(hit, into);
            return true;
        }

        // A film has no live rules to ask (23 Nov, replay-click): its kind's card from the film's own content, with the
        // health the picture holds. The rest of its live part (a special's countdown) waits for core's fields in the picture.
        bool FilmEnemyCard(int enemyId, UiEnemyCard into)
        {
            var st = State;
            for (int i = 0; i < st.enemyCount; i++)
            {
                var e = st.enemies[i];
                if (e.id != enemyId) continue;
                if (!TryEnemyKindCard(e.kind, into)) return false;
                into.id = enemyId; into.hp = e.hp; into.maxHp = e.maxHp;
                return true;
            }
            return false;
        }

        UiEnemyCard EnemyCardFrom(RealSim.EnemyAnswer a)
        {
            if (a == null) return null;
            var c = a.Card;
            var made = new UiEnemyCard
            {
                id = c.Id, kind = Name(runner.Sim.EnemyNames, c.Kind), name = c.Name,
                hp = c.Hp, maxHp = c.MaxHp, damage = c.Damage, attacksPerSecond = c.AttacksPerSecond, speed = c.Speed, armor = c.Armor, attackRange = c.AttackRange,
                flies = c.Flies, boss = c.Boss, onlyTowersHurt = c.OnlyTowersHurt,
                special = c.Special, specialEverySeconds = c.SpecialEverySeconds, specialIn = c.SpecialIn,
            };
            foreach (var d in a.Resists) made.resists[d.Kind] = d.Scale;
            foreach (var d in a.WeakTo) made.weakTo[d.Kind] = d.Scale;
            return made;
        }

        static void CopyEnemyCard(UiEnemyCard from, UiEnemyCard into)
        {
            into.id = from.id; into.kind = from.kind; into.name = from.name;
            into.hp = from.hp; into.maxHp = from.maxHp; into.damage = from.damage; into.attacksPerSecond = from.attacksPerSecond;
            into.speed = from.speed; into.armor = from.armor; into.attackRange = from.attackRange;
            into.flies = from.flies; into.boss = from.boss; into.onlyTowersHurt = from.onlyTowersHurt;
            into.special = from.special; into.specialEverySeconds = from.specialEverySeconds; into.specialIn = from.specialIn;
            into.resists.Clear(); foreach (var kv in from.resists) into.resists[kv.Key] = kv.Value;
            into.weakTo.Clear(); foreach (var kv in from.weakTo) into.weakTo[kv.Key] = kv.Value;
        }

        public bool TryLinks(int buildingId, List<UiPieceLink> into)
        {
            into.Clear();
            if (!(runner.Sim is RealSim real)) return false;
            bool have = links.Get(buildingId, out var hit, out bool askNow);
            if (askNow) links.Ask<List<UiPieceLink>>(buildingId, () => real.LinksOf(buildingId), list => list);
            if (!have) return false;
            into.AddRange(hit);
            return true;
        }

        // A belt between two free points: asked on the sim thread, cached per pair (to a quarter metre)
        // like the other answers; false with "unchecked" until the first answer.
        public bool TryRoutePoints(Vector2 from, Vector2 to, List<Vector2> into, out string reason) => TryRoutePoints(from, to, into, out reason, out _);

        // The same, and whether the sim turned the route round: true when items will flow from "to"
        // to "from" (a belt runs from what gives to what takes, whichever way it was drawn).
        public bool TryRoutePoints(Vector2 from, Vector2 to, List<Vector2> into, out string reason, out bool reversed)
        {
            into.Clear(); reason = "unchecked"; reversed = false;
            if (!(runner.Sim is RealSim real)) return false;
            var key = (Mathf.RoundToInt(from.x * 4), Mathf.RoundToInt(from.y * 4), Mathf.RoundToInt(to.x * 4), Mathf.RoundToInt(to.y * 4));
            bool have = pointRoutes.Get(key, out var hit, out bool askNow);
            if (askNow) pointRoutes.Ask<(bool, string, List<Vector2>, bool)>(key, () => real.RoutePoints(from, to), r => r);
            if (!have) return false;
            reason = hit.reason;
            reversed = hit.reversed;
            into.AddRange(hit.points);
            return hit.ok;
        }

        // Where the maker's output already runs (RouteBelt answered no_output, sim 9bf7d39), for ui's red mark; false otherwise or
        // before the answer came.
        public bool TryRouteOutputAt(int fromId, int toId, out Vector2 at)
        {
            at = default;
            return runner.Sim is RealSim real && real.RouteOutputAt(fromId, toId, out at);
        }

        // His belt gesture (13 Nov evening): a belt out of a building to where the drag ends, and from open ground or a belt into a
        // building. Asked on the sim thread like TryRoutePoints (false until the answer is in, then the cached answer), only routes
        // PlaceBelt takes, the sim's reason as is.
        public bool TryRouteOut(int fromId, Vector2 to, List<Vector2> into, out string reason) => SideRoute(1, fromId, to, into, out reason);
        public bool TryRouteIn(Vector2 from, int toId, List<Vector2> into, out string reason) => SideRoute(2, toId, from, into, out reason);
        bool SideRoute(int way, int id, Vector2 spot, List<Vector2> into, out string reason)
        {
            into.Clear(); reason = "unchecked";
            if (!(runner.Sim is RealSim real)) return false;
            var key = (id, way, Mathf.RoundToInt(spot.x * 4), Mathf.RoundToInt(spot.y * 4));
            bool have = sideRoutes.Get(key, out var hit, out bool askNow);
            if (askNow) sideRoutes.Ask<(bool, string, List<Vector2>)>(key, () => way == 1 ? real.RouteOut(id, spot) : real.RouteIn(spot, id), r => r);
            if (!have) return false;
            reason = hit.reason;
            into.AddRange(hit.points);
            return hit.ok;
        }
        readonly AskedCache<(int, int, int, int), (bool ok, string reason, List<Vector2> points)> sideRoutes;

        // Named ports (ui 2e5d90d, case 5: let go on a building enters by the free input nearest the pointer; sim 311af55). Asked on the sim
        // thread like the routes above: false until the answer is in, then the cached answer. Port -1: any free one.
        public bool TryPorts(int buildingId, bool inputs, List<UiPort> into)
        {
            into.Clear();
            if (!(runner.Sim is RealSim real)) return false;
            var key = (buildingId, inputs);
            bool have = ports.Get(key, out var hit, out bool askNow);
            if (askNow) ports.Ask<List<(Vector2 tile, int side, bool taken)>>(key, () => real.Ports(buildingId, inputs),
                r => { var l = new List<UiPort>(r.Count); foreach (var p in r) l.Add(new UiPort { tile = p.tile, side = p.side, taken = p.taken }); return l; });
            if (!have) return false;
            into.AddRange(hit);
            return true;
        }
        public bool TryRouteInPort(Vector2 from, int toId, int port, List<Vector2> into, out string reason) => PortRoute(2, toId, port, -1, from, into, out reason);
        public bool TryRouteOutPort(int fromId, Vector2 to, int port, List<Vector2> into, out string reason) => PortRoute(1, fromId, port, -1, to, into, out reason);
        public bool TryRouteBeltPorts(int fromId, int toId, int outPort, int inPort, List<Vector2> into, out string reason)
        {
            into.Clear(); reason = "unchecked";
            if (!(runner.Sim is RealSim real)) return false;
            var key = (fromId, toId, 3, outPort, inPort);
            bool have = portRoutes.Get(key, out var hit, out bool askNow);
            if (askNow) portRoutes.Ask<(bool, string, List<Vector2>)>(key, () => real.RouteBeltPorts(fromId, toId, outPort, inPort), r => r);
            if (!have) return false;
            reason = hit.reason;
            into.AddRange(hit.points);
            return hit.ok;
        }
        bool PortRoute(int way, int id, int port, int unused, Vector2 spot, List<Vector2> into, out string reason)
        {
            into.Clear(); reason = "unchecked";
            if (!(runner.Sim is RealSim real)) return false;
            var key = (id, way * 100 + port + 1, Mathf.RoundToInt(spot.x * 4), Mathf.RoundToInt(spot.y * 4), 0);
            bool have = portRoutes.Get(key, out var hit, out bool askNow);
            if (askNow) portRoutes.Ask<(bool, string, List<Vector2>)>(key, () => way == 1 ? real.RouteOutPort(id, spot, port) : real.RouteInPort(spot, id, port), r => r);
            if (!have) return false;
            reason = hit.reason;
            into.AddRange(hit.points);
            return hit.ok;
        }
        readonly AskedCache<(int, int, int, int, int), (bool ok, string reason, List<Vector2> points)> portRoutes;
        readonly AskedCache<(int, bool), List<UiPort>> ports;

        // A click the screen blocked before sending anything (13 Nov, the refused side file beside the run log): ui calls it with
        // the tool tried ("PlaceBuilding", "PlaceBelt", "PlaceWall", "MoveUnits", ...), the kind (building, wall or unit kind, or
        // null), the world spot clicked (or null), the reason code and the sentence shown (null: the table's words for the code).
        // Never sent to the sim, never in the command record, never read by a replay. Main thread.
        public void NoteBlocked(string tried, string kind, Vector2? at, string reason, string words = null)
        {
            if (runner.Sim is RealSim real) real.NoteBlocked(tried, kind, at, reason, words);
        }

        // RouteBelt answered no_output with FromJunction (sim 26c9b3c): draw the belt from the junction already on its belt.
        public bool TryRouteFromJunction(int fromId, int toId) => runner.Sim is RealSim real && real.RouteFromJunction(fromId, toId);

        public bool TryRouteBelt(int fromId, int toId, List<Vector2> into, out string reason)
        {
            into.Clear(); reason = "unchecked";
            if (!(runner.Sim is RealSim real)) return false;
            long key = ((long)fromId << 32) | (uint)toId;
            bool have = routes.Get(key, out var hit, out bool askNow);
            if (askNow) routes.Ask<(bool, string, List<Vector2>)>(key, () => real.Route(fromId, toId), r => r);
            if (!have) return false;
            reason = hit.reason;   // the sim's own words, as is
            into.AddRange(hit.points);
            return hit.ok;
        }

        readonly AskedCache<string, UiResult> checks;
        readonly AskedCache<int, List<UiSocket>> sockets;
        readonly AskedCache<int, List<UiPieceLink>> links;
        readonly AskedCache<int, UiBuildingStats> stats;
        readonly AskedCache<int, UiEnemyCard> enemyCards, kindCards;
        readonly AskedCache<(int, int, int, int), (bool ok, string reason, List<Vector2> points, bool reversed)> pointRoutes;
        readonly AskedCache<long, (bool ok, string reason, List<Vector2> points)> routes;
        // The buildings whose sockets the UI asked for, and when: the world draws their notches.
        public static readonly Dictionary<int, float> Asked = new Dictionary<int, float>();
        public bool SocketsOf(int buildingId, List<UiSocket> into)
        {
            into.Clear();
            if (!sockets.Last(buildingId, out var hit)) return false;
            into.AddRange(hit);
            return true;
        }

        // A command's content as text: its type and every public field (points rounded to centimetres).
        // The same placement asked again (the ghost resting on one spot): reuse the last key, no allocation.
        static object lastKeyed;
        static string lastKey;
        static string KeyOf(object c)
        {
            if (lastKeyed != null && SameAsLast(c)) return lastKey;
            lastKey = MakeKey(c);
            lastKeyed = Copy(c);
            return lastKey;
        }
        static bool SameAsLast(object c)
        {
            switch (c)
            {
                case PlaceBuilding a when lastKeyed is PlaceBuilding b: return a.kind == b.kind && a.rotation == b.rotation && a.byPlayer == b.byPlayer && Close(a.pos, b.pos);
                case PlaceWall a when lastKeyed is PlaceWall b: return a.kind == b.kind && Close(a.from, b.from) && Close(a.to, b.to) && SamePoints(a.points, b.points);
                case PlaceTrap a when lastKeyed is PlaceTrap b: return a.kind == b.kind && Close(a.from, b.from) && Close(a.to, b.to);
                case Remove a when lastKeyed is Remove b: return a.id == b.id;
                case PlaceBeltPiece a when lastKeyed is PlaceBeltPiece b: return a.toSide == b.toSide && Close(a.pos, b.pos);
                // A belt drag: the same line from the same ends (13 Nov evening: pressedOn and releasedOn, the building the drag was
                // pressed and released on, 0 open ground or a belt, null the two tap route), so a check is never reused when the ends changed.
                case PlaceBelt a when lastKeyed is PlaceBelt b: return a.kind == b.kind && a.pressedOn == b.pressedOn && a.releasedOn == b.releasedOn && SamePoints(a.points, b.points);
                case UpgradeBuilding a when lastKeyed is UpgradeBuilding b: return a.id == b.id;
                case MoveBuilding a when lastKeyed is MoveBuilding b: return a.id == b.id && a.rotation == b.rotation && Close(a.pos, b.pos);
                default: return false;
            }
        }
        static bool SamePoints(List<Vector2> a, List<Vector2> b)
        {
            int na = a?.Count ?? 0, nb = b?.Count ?? 0;
            if (na != nb) return false;
            for (int i = 0; i < na; i++) if (!Close(a[i], b[i])) return false;
            return true;
        }
        static bool Close(Vector2 a, Vector2 b) => Mathf.RoundToInt(a.x * 100) == Mathf.RoundToInt(b.x * 100) && Mathf.RoundToInt(a.y * 100) == Mathf.RoundToInt(b.y * 100);
        static object Copy(object c) => c switch
        {
            PlaceBuilding a => new PlaceBuilding { kind = a.kind, pos = a.pos, rotation = a.rotation, byPlayer = a.byPlayer },
            PlaceWall a => new PlaceWall { kind = a.kind, from = a.from, to = a.to, points = a.points != null ? new List<Vector2>(a.points) : null },
            PlaceTrap a => new PlaceTrap { kind = a.kind, from = a.from, to = a.to },
            Remove a => new Remove { id = a.id },
            MoveBuilding a => new MoveBuilding { id = a.id, pos = a.pos, rotation = a.rotation },
            UpgradeBuilding a => new UpgradeBuilding { id = a.id },
            ResetTowerCounters a => new ResetTowerCounters { id = a.id },
            SetTowerAmmo a => new SetTowerAmmo { id = a.id, item = a.item },
            PlaceBeltPiece a => new PlaceBeltPiece { pos = a.pos, toSide = a.toSide },
            PlaceBelt a => new PlaceBelt { kind = a.kind, pressedOn = a.pressedOn, releasedOn = a.releasedOn, points = a.points != null ? new List<Vector2>(a.points) : null },
            _ => null,
        };
        static string MakeKey(object c)
        {
            var sb = new System.Text.StringBuilder(c.GetType().Name);
            foreach (var f in c.GetType().GetFields())
            {
                sb.Append('|');
                Append(sb, f.GetValue(c));
            }
            return sb.ToString();
        }
        static void Append(System.Text.StringBuilder sb, object v)
        {
            if (v is Vector2 p) sb.Append(Mathf.RoundToInt(p.x * 100)).Append(',').Append(Mathf.RoundToInt(p.y * 100));
            else if (v is string str) sb.Append(str);
            else if (v is System.Collections.IEnumerable list) { foreach (var x in list) { Append(sb, x); sb.Append(';'); } }
            else sb.Append(v);
        }
    }
}
