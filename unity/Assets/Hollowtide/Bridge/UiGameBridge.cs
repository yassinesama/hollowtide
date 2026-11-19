using System;
using System.Collections.Generic;
using Hollowtide.UI;
using Newtonsoft.Json.Linq;
using UnityEngine;

namespace Hollowtide.Bridge
{
    // The UI's door into the game (IUiGame, defined by shift-ui in UI/Scripts/UiModel.cs).
    // Refresh() fills the UI's state in place from the current snapshot once per frame; Send passes
    // a command to the sim through the runner and calls back on the main thread with the answer.
    public sealed class UiGameBridge : IUiGame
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
                        if (row.kind == "belt") row.buildSeconds = tables.Belt.BuildSeconds;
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
            if (!(runner.Sim is RealSim real) || into == null) return false;
            bool have = enemyCards.Get(enemyId, out var hit, out bool askNow);
            if (askNow) enemyCards.Ask<RealSim.EnemyAnswer>(enemyId, () => real.EnemyCardOf(enemyId), EnemyCardFrom);
            if (!have || hit == null) return false;
            CopyEnemyCard(hit, into);
            return true;
        }

        public bool TryEnemyKindCard(string kind, UiEnemyCard into)
        {
            if (!(runner.Sim is RealSim real) || into == null || kind == null) return false;
            int k = -1;
            var names = runner.Sim.EnemyNames;
            for (int i = 0; i < names.Count; i++) if (names[i] == kind) { k = i; break; }
            if (k < 0) return false;
            bool have = kindCards.Get(k, out var hit, out bool askNow);
            if (askNow) kindCards.Ask<RealSim.EnemyAnswer>(k, () => real.EnemyKindCardOf(k), EnemyCardFrom);
            if (!have || hit == null) return false;
            CopyEnemyCard(hit, into);
            return true;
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
            UpgradeTower a => new UpgradeTower { id = a.id },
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

        // Play again: a fresh run on the same map with a new seed, then the UI clears itself.
        // Another world: "first" or "equilibrium" (content/maps/<id>.json). The map sets its own ring.
        public void RestartOnMap(string mapId, Action done)
        {
            runner.MapName = "maps/" + mapId;
            int ring = MapRing(runner.MapName, Catalog != null ? Catalog.maxRing : 0);
            if (Catalog != null) Catalog.maxRing = ring;
            runner.MaxRing = ring;
            Restart(done);
        }

        // The admin panel's ring buttons: a new run on that map with rings 0 up to this one open
        // (buildings, items and rifts of higher rings stay out), the bar rebuilt to match.
        public void RestartOnMapAtRing(string mapId, int ring, Action done)
        {
            runner.MapName = "maps/" + mapId;
            ring = Mathf.Clamp(ring, 0, 3);
            if (Catalog != null) Catalog.maxRing = ring;
            runner.MaxRing = ring;
            Restart(done);
        }

        // Which game runs: the menu's three choices. "play" the first map at level 1 with the ladder,
        // "tutorial" First Night, "sandbox" the equilibrium world. RealSim reads TutorialRun when it makes a sim.
        public static bool TutorialRun;
        // The guided game to play by its id (tutorial.json "games"), null for the file's start game. RealSim passes it as SimOptions.GuidedId.
        public static string GuidedRunId;
        bool startingGame;

        // A guided game's map from content (tutorial.json: each game names its map), the file's start game when id is null.
        string GuidedMap(string id)
        {
            if (runner.Sim is RealSim real)
            {
                var c = real.Sim.Content;
                if (id == null && c.GuidedStart >= 0 && c.GuidedStart < c.Guided.Count) return c.Guided[c.GuidedStart].Map;
                foreach (var plan in c.Guided) if (plan.Id == id && !string.IsNullOrEmpty(plan.Map)) return plan.Map;
            }
            Debug.LogWarning("guided game " + (id ?? "start") + ": no map in content, First Night's map instead");
            return GameMaps.Id(GameMaps.Tutorial);
        }

        // done always comes, even after a failure: the UI's menu closes on it. Modes (11 Nov start menu): "campaign"
        // the valley, "play" mountain hold (both a new game in the save slot), "endless" the endless world,
        // "tutorial" First Night, "sandbox" as endless, "map:<id>" a test map (never saved, so a test never
        // replaces the player's game).
        // ui's build bar (sim d264560, sim.Bill): what a kind costs now, whether the pile pays and what it lacks. False when the
        // game cannot say (no real sim, an unknown kind): the screen then keeps its own count.
        public bool TryBill(string kind, out string shortReason, Dictionary<string, int> pays, Dictionary<string, int> missing)
        {
            shortReason = null;
            var bill = runner.Sim is RealSim real ? real.Sim.Bill(kind) : null;
            if (bill == null) return false;
            shortReason = bill.Short;
            pays?.Clear(); missing?.Clear();
            if (bill.Pays != null && pays != null) foreach (var kv in bill.Pays) pays[kv.Key] = kv.Value;
            if (bill.Missing != null && missing != null) foreach (var kv in bill.Missing) missing[kv.Key] = kv.Value;
            return true;
        }

        // A tower kind's reach now with bought research (sim.GhostRange); -1 when the game cannot say.
        public float GhostRange(string kind) => runner.Sim is RealSim real ? real.Sim.GhostRange(kind) : -1f;

        // ui's placement tool, every frame a lumber camp or mine is held (12 Nov): the world makes the trees in its reach blink.
        public void HoldWorkReach(Vector2 ghostPos, float radius, bool trees) => WorkReach.Hold(ghostPos, radius, trees);

        public static float StartAskedAt = -1f; public static string StartAskedFor;
        // 19 Nov (his slow, frozen starts): the world builds in slices; while it does, ui keeps its loading picture up and shows the stage
        // and how far along (0 to 1). On from the first frame of a build until the built world has drawn once.
        public static bool WorldLoading; public static string WorldLoadingStage = ""; public static float WorldLoadingFraction;
        // ui 0645af4c reads them through IUiGame (it has no reference into Bridge). Also on while the sim starts (StartRun), before
        // the world's first slice.
        bool IUiGame.WorldLoading => WorldLoading || SimRunner.Starting;
        string IUiGame.WorldLoadingStage => SimRunner.Starting ? "Starting the game" : WorldLoadingStage;
        float IUiGame.WorldLoadingFraction => SimRunner.Starting ? 0f : WorldLoadingFraction;
        public void StartGame(string mode, Action done = null)
        {
            if (startingGame || SaveResume.Busy) { done?.Invoke(); return; }
            startingGame = true;
            StartAskedAt = UnityEngine.Time.realtimeSinceStartup; StartAskedFor = mode;   // the start's clock (19 Nov, his slow starts)
            // "guided:<id>" a guided game by its id (the finish card's Next), "guided:" the file's start game (sim 425fc3f).
            bool guided = mode != null && mode.StartsWith("guided:");
            GuidedRunId = guided && mode.Length > 7 ? mode.Substring(7) : null;
            TutorialRun = mode == "tutorial" || guided;
            bool test = mode != null && mode.StartsWith("map:");
            TestMapRun = test;
            SaveSlot.Held = false;
            bool fresh = mode == "play" || mode == "campaign";
            if (fresh) { SaveSlot.Clear(); SaveSlot.ResumeDiffers = false; SaveSlot.ResumedOther = false; Saved = null; }   // a new game takes the slot
            string map = test ? mode.Substring(4)
                : guided ? GuidedMap(GuidedRunId)
                : GameMaps.Id(mode == "campaign" ? GameMaps.Campaign : mode == "sandbox" || mode == "endless" ? GameMaps.Sandbox : mode == "tutorial" ? GameMaps.Tutorial : GameMaps.Play);
            mapFailedNow = false; MapCannotLoad = null;
            try { RestartOnMap(map, null); }
            catch (Exception e) { Debug.LogError("start game failed: " + e.Message); }
            startingGame = false;
            if (mapFailedNow) { MenuUp = true; SaveSlot.Held = true; runner.SetSpeed(0); done?.Invoke(); return; }   // stays on the menu, saying why
            MenuUp = false;
            runner.SetSpeed(1);
            done?.Invoke();
        }

        // The start menu (design and ui, 11 Nov). A plain launch opens on it with a paused stand-in run behind
        // (MainBoot sets MenuUp and SaveSlot.Held); nothing resumes by itself any more.
        public static bool MenuUp;
        // The one saved game, read at boot without replaying it; null when none.
        public static SaveSlot.Found Saved;
        // A test map from the menu's Tests row: its run never writes the save.
        public static bool TestMapRun;
        public bool MenuFirst => MenuUp;
        public bool HasSave => Saved != null;
        public string SaveSummary
        {
            get
            {
                if (Saved == null) return null;
                string map = MapTitle(Saved.MapName) ?? GameMaps.Id(Saved.MapName);
                if (Saved.Night > 0) return $"Night {Saved.Night}, {map}";
                int minutes = Mathf.RoundToInt(Saved.EndTick * Hollowtide.Core.SimTime.Dt / 60f);
                return $"{map}, {minutes} min in";
            }
        }
        // The build, for the menu and the top strip (13 Nov night; ui's names): local build time in ISO ("2026-11-13T23:09", "editor"
        // in the editor), "quick" (Mono) or "full" (IL2CPP), the sim and content commits it was built on. BuildStamp.Text is one line.
        public string BuildTime => Hollowtide.Bridge.BuildStamp.BuiltAt;
        // 16 Nov: his Save was picked up; a file of his that did not parse is named, the built one was used.
        public string BuildKind => Hollowtide.Bridge.BuildStamp.Kind
            + (ContentSource.RepoMaps == null ? "" : ContentSource.RepoContent ? ", content from your folder" : ", maps from your folder")
            + (ContentSource.BadFiles.Count > 0 ? ", COULD NOT READ " + string.Join(", ", ContentSource.BadFiles) + " (built copy used)" : "");
        public string SimCommit => Hollowtide.Bridge.BuildStamp.Sim;
        public string ContentCommit => Hollowtide.Bridge.BuildStamp.Content;
        public float LoadProgress => SaveResume.Progress;
        // The Continue panel's numbers (13 Nov night): the tick reached and the tick to reach, "state" or "replay", and why a full
        // replay (the state's refusal in its words). Read any time; zeros when idle.
        public int LoadTickReached => SaveResume.TickReached;
        public int LoadTickTarget => SaveResume.TickTarget;
        public string LoadWay => SaveResume.Way;
        public string LoadWhyReplay => SaveResume.WhyReplay;
        // After Continue: why the game shown is not exactly his (the replay ended at another tick or state), null when it is.
        public string ResumeMismatch => resumeRefused ?? SaveResume.Mismatch;
        // 19 Nov (design: an old save must be refused with a clear message, never a silent new game): set when Continue could not
        // load the save, said by the menu once the new game stands (HollowtideUI says ResumeMismatch), then cleared on the next start.
        string resumeRefused;
        // Cancel or Escape on the panel: the replay stops, the menu stays, the save is kept as it was (never written, never dropped).
        public void CancelLoad() => SaveResume.Cancel();
        // True when the last Continue ended by CancelLoad (its done is then called with the menu still up).
        public bool LoadCancelled => SaveResume.Cancelled || continueRefusedNow;
        bool continueRefusedNow;

        // 19 Nov (design and ui's IUiGame.SaveCannotLoad): null when the saved game loads in this build, else one plain line for the
        // start menu, which greys Continue and offers New game. Probed once per save on a thread (about a second), null until known.
        public string SaveCannotLoad
        {
            get
            {
                var save = Saved;
                if (save == null) return null;
                if (!ReferenceEquals(probedSave, save))
                {
                    probedSave = save; probeAnswer = null; probeDone = false;
                    var content = MenuContent;
                    // 19 Nov (the 12:04 freeze: the probe built a whole second sim beside a shader compile): one answer per save and content,
                    // kept; a new probe on its own thread at the lowest priority, so it can never take the frame's time.
                    string key = ProbeKey(save, content);
                    if (probeCache.TryGetValue(key, out var known)) { probeAnswer = known; probeDone = true; }
                    else
                    {
                        var th = new System.Threading.Thread(() =>
                        {
                            var why = SaveResume.ProbeWhyNot(save, content);
                            lock (probeCache) probeCache[key] = why;
                            if (ReferenceEquals(probedSave, save)) { probeAnswer = why; probeDone = true; }
                        }) { IsBackground = true, Priority = System.Threading.ThreadPriority.Lowest, Name = "Hollowtide save probe" };
                        th.Start();
                    }
                }
                if (!probeDone || probeAnswer == null) return null;
                return $"Saved game{(save.Night > 0 ? ", night " + save.Night : "")}: {probeAnswer}, cannot be continued in this one";
            }
        }
        SaveSlot.Found probedSave; volatile string probeAnswer; volatile bool probeDone;
        static readonly Dictionary<string, string> probeCache = new Dictionary<string, string>();
        // A save and the content it is probed against, as one key: the save's text, its saved state's size and the content files' texts.
        static string ProbeKey(SaveSlot.Found save, IReadOnlyDictionary<string, string> content)
        {
            unchecked
            {
                int c = 17;
                foreach (var kv in content) c = c * 31 + (kv.Key.GetHashCode() ^ (kv.Value?.Length ?? 0) ^ (kv.Value?.GetHashCode() ?? 0));
                return $"{save.MapName}|{save.Text?.Length}|{save.Text?.GetHashCode()}|{content.Count}|{c}";
            }
        }
        // The content read once each time the menu comes up (it was read twice per Back to menu: 40 files from his folder each time).
        IReadOnlyDictionary<string, string> menuContent;
        IReadOnlyDictionary<string, string> MenuContent => menuContent ??= ContentSource.LoadAll();
        Action continueDone;

        // Continue: the save replays off the main thread (SaveResume) while the menu shows LoadProgress; done comes
        // once the resumed run is up. A save that cannot be resumed is dropped and a new game on mountain hold starts.
        public void ContinueSave(Action done)
        {
            if (Saved == null || SaveResume.Busy || continueDone != null) { done?.Invoke(); return; }
            resumeRefused = null;
            continueDone = done ?? (() => { });
            SaveResume.Begin(Saved, MenuContent, Application.platform == RuntimePlatform.WebGLPlayer);
        }

        void PollContinue()
        {
            if (continueDone == null) return;
            SaveResume.Slice();
            if (SaveResume.Busy) return;
            var done = continueDone;
            continueDone = null;
            if (SaveResume.Cancelled) { done(); return; }   // stopped by the player: done with LoadCancelled true, the menu stays, the save kept
            if (!SaveResume.Ready)
            {
                // 19 Nov (design: nothing is deleted by trying): the save is kept and the menu stays, saying why; the old slot is only
                // replaced when he starts and saves a new game.
                Debug.Log($"save: kept, it did not resume here: {SaveResume.Error ?? "no reason given"}");
                resumeRefused = $"Your saved game (night {Saved?.Night}) was made by an older version of the game and cannot be continued in this one. Start a new game.";
                continueRefusedNow = true;
                done();
                continueRefusedNow = false;
                return;
            }
            TutorialRun = false; TestMapRun = false;
            SaveSlot.Held = false;
            SaveSlot.ResumedOther = Saved.Other != null;
            runner.MapName = Saved.MapName;
            runner.MaxRing = Saved.Ring;
            if (Catalog != null) Catalog.maxRing = Saved.Ring;
            // 19 Nov (Yassine: "have a loading screen when resuming, until it catches up to the right state"): ui's loading screen
            // covers the game, held still and silent, from here until the world has drawn the restored state for a few frames
            // (every building, belt item, wall and enemy placed); then the game runs, the sound comes back and the screen fades.
            Loading(true, -1f);
            Restart(() => { MenuUp = false; runner.SetSpeed(0); resumeReveal = done; resumeFramesAt = WorldFrames; resumeAsked = UnityEngine.Time.realtimeSinceStartup; });
        }

        // Frames the world has drawn since the game started (WorldGame counts them after its last draw step).
        public static int WorldFrames;
        // True while the resume's loading screen covers the game (checks read it: no world frame shows before the state is caught up).
        public static bool ResumeCovered { get; private set; }
        public static int ResumeFramesHidden { get; private set; }
        Action resumeReveal; int resumeFramesAt; float resumeAsked, volumeBefore = 1f;
        const int ResumeFramesToSettle = 4;

        void Loading(bool on, float progress)
        {
            var hud = UnityEngine.Object.FindFirstObjectByType<HollowtideUI>();
            if (on)
            {
                if (!ResumeCovered) { volumeBefore = AudioListener.volume; AudioListener.volume = 0f; ResumeFramesHidden = 0; }
                ResumeCovered = true;
                hud?.SendMessage("ShowLoading", progress, SendMessageOptions.DontRequireReceiver);
            }
            else
            {
                ResumeCovered = false;
                AudioListener.volume = TestRun.Muted ? 0f : volumeBefore;   // a muted test run stays silent whatever came before
                hud?.SendMessage("HideLoading", SendMessageOptions.DontRequireReceiver);
            }
        }

        // Each frame while a resume is being revealed: wait for the restored run's snapshot to be drawn a few frames, then let it go.
        void PollReveal()
        {
            if (resumeReveal == null) return;
            if (ResumeCovered) ResumeFramesHidden = WorldFrames - resumeFramesAt;
            Loading(true, -1f);
            bool drawn = runner.Cur != null && WorldFrames - resumeFramesAt >= ResumeFramesToSettle;
            if (!drawn && UnityEngine.Time.realtimeSinceStartup - resumeAsked < 20f) return;   // never stuck behind the screen
            var done = resumeReveal; resumeReveal = null;
            Debug.Log($"save: resumed and drawn {WorldFrames - resumeFramesAt} frames under the loading screen in {UnityEngine.Time.realtimeSinceStartup - resumeAsked:F1} s, revealed");
            runner.SetSpeed(1);
            Loading(false, 0f);
            done();
        }

        // ---------- The replay viewer (13 Nov, Yassine through design; ui's contract a27218b) ----------
        // A bot game from replays/<id>/ played with no player input on the normal world view, at 1 to 10 times, paused, jumped
        // forward and back (the nearest keyframe loaded, then run forward), to a mark or a night. Exact: the same sim and options
        // as the batchmode run that made it (BotRecord). His own saved game is never read or written while one plays.
        static readonly int[] ReplaySpeeds = { 1, 2, 3, 5, 10 };
        string replayDir; ReplayStore.Meta replayMeta; List<int> replayKeys; List<ReplayStore.Mark> replayMarks;
        bool replayOn, replaySeeking, replayPlaying; int replaySpeed = 1;
        readonly UiReplay replayView = new UiReplay();
        readonly object killsLock = new object();
        readonly Dictionary<string, int> killsNow = new Dictionary<string, int>();
        // The world's camera (WorldGame sets these): whether it follows the hero, and turning that on or off.
        public static Func<bool> CameraFollows; public static Action<bool> SetCameraFollow;

        public List<UiReplayEntry> Replays
        {
            get
            {
                var list = new List<UiReplayEntry>();
                foreach (var (_, m) in ReplayStore.All())
                {
                    string why = ReplayStore.NotPlayable(m);
                    list.Add(new UiReplayEntry { id = m.id, personality = m.personality, map = System.IO.Path.GetFileName(m.map), reached = m.reached, why = m.why, playable = why == null, notPlayable = why });
                }
                // The tournament's records (13 Nov, event sourced): played from their commands, only on a build that computes as .NET.
                foreach (var r in ReplayStore.Records())
                {
                    string why = ReplayStore.RecordNotPlayable(r);
                    list.Add(new UiReplayEntry { id = "rec:" + r.id, personality = r.personality, map = r.map, reached = $"{r.personality}, {r.map}, {r.result} night {r.lastNight}", why = r.why, playable = why == null, notPlayable = why });
                }
                // The tournament's films (13 Nov): its best and worst games per bot, played like a video.
                foreach (var f in ReplayStore.Films())
                {
                    string why = ReplayStore.FilmNotPlayable(f);
                    list.Add(new UiReplayEntry { id = "film:" + f.id, personality = f.personality, map = f.map, reached = $"{f.personality}, {f.map}, {f.result} night {f.lastNight}", why = f.why, playable = why == null, notPlayable = why });
                }
                return list;
            }
        }

        public bool ReplayOn => replayOn;

        public void StartReplay(string id, Action done)
        {
            if (id != null && id.StartsWith("film:")) { StartFilm(id.Substring(5), done); return; }
            filmOn = false;
            if (id != null && id.StartsWith("rec:"))
            {
                // A tournament record (event sourced, 13 Nov): its commands simulated from the nearest checkpoint, as the app's own recordings.
                var r = ReplayStore.Records().Find(x => x.id == id.Substring(4));
                if (r == null || ReplayStore.RecordNotPlayable(r) != null) { Debug.LogWarning("record: cannot play " + id + ": " + (r == null ? "not found" : ReplayStore.RecordNotPlayable(r))); done?.Invoke(); return; }
                var meta = new ReplayStore.Meta { id = id, personality = r.personality, map = "maps/" + r.map, seed = r.seed, ring = 3, ticks = r.endTick > 0 ? r.endTick : r.ticks, tournamentNights = true, hash = r.hash };
                StartFromLog(r.dir, meta, r.marks.Count > 0 ? r.marks : ReplayStore.ReadMarks(r.dir), done);
                return;
            }
            var found = ReplayStore.All().Find(e => e.meta.id == id);
            if (found.meta == null || ReplayStore.NotPlayable(found.meta) != null) { Debug.LogWarning("replay: cannot play " + id); done?.Invoke(); return; }
            StartFromLog(found.dir, found.meta, ReplayStore.ReadMarks(found.dir), done);
        }

        // A game played from its command log: the sim made as the log says, the commands applied at their ticks, the checkpoints for jumps.
        void StartFromLog(string dir, ReplayStore.Meta meta, List<ReplayStore.Mark> marks, Action done)
        {
            ReplayFile file;
            try { file = ReplayFile.Load(System.IO.Path.Combine(dir, "log.txt")); }
            catch (Exception e) { Debug.LogError("replay: log could not load: " + e.Message); done?.Invoke(); return; }
            if (file.EndTick <= 0) file.EndTick = meta.ticks;   // a record's log may end on its last command, with no end line
            replayDir = dir; replayMeta = meta;
            replayKeys = ReplayStore.Keyframes(dir); replayMarks = marks;
            RealSim.NextReplay = file; RealSim.NextTournamentNights = meta.tournamentNights;
            RunLog.Enabled = false;
            TutorialRun = false; TestMapRun = false; GuidedRunId = null;
            SaveSlot.Held = true;   // the save is off for a replay run anyway (RealSim: Replay set); held too, belt and braces
            runner.MapName = meta.map; runner.MaxRing = meta.ring;
            if (Catalog != null) Catalog.maxRing = meta.ring;
            runner.MaxSpeed = 10;
            runner.Restart(meta.seed, () =>
            {
                WatchKills(new Dictionary<string, int>());
                runner.SetSpeed(0); replayPlaying = false; replaySpeed = 1;
                replayOn = true; replaySeeking = false; MenuUp = false;
                SetCameraFollow?.Invoke(true);
                Debug.Log($"replay: {meta.id} on {meta.map}, seed {meta.seed}, {file.CommandCount} commands, {replayKeys.Count} keyframes");
                done?.Invoke();
            });
        }

        // A tournament film: FilmSource in place of the sim, the same transport (play, speeds, jumps, marks), no kill counts.
        bool filmOn;
        void StartFilm(string id, Action done)
        {
            var f = ReplayStore.Films().Find(x => x.id == id);
            if (f == null || ReplayStore.FilmNotPlayable(f) != null) { Debug.LogWarning("film: cannot play " + id); done?.Invoke(); return; }
            replayDir = null; replayKeys = new List<int>(); replayMarks = f.marks;
            replayMeta = new ReplayStore.Meta { id = "film:" + f.id, personality = f.personality, map = "maps/" + f.map, seed = f.seed, ring = 3, ticks = f.ticks };
            FilmSource.NextFilm = f.path;
            RunLog.Enabled = false;
            TutorialRun = false; TestMapRun = false; GuidedRunId = null;
            SaveSlot.Held = true;
            runner.MapName = "maps/" + f.map; runner.MaxRing = 3;
            if (Catalog != null) Catalog.maxRing = 3;
            runner.MaxSpeed = 10;
            runner.Restart(f.seed, () =>
            {
                if (runner.Sim is FilmSource film) replayMeta.ticks = film.LastTick;
                lock (killsLock) killsNow.Clear();
                runner.SetSpeed(0); replayPlaying = false; replaySpeed = 1;
                replayOn = true; filmOn = true; replaySeeking = false; MenuUp = false;
                SetCameraFollow?.Invoke(true);
                Debug.Log($"film: {f.id} on {f.map}, ticks {replayMeta.ticks}");
                done?.Invoke();
            });
        }

        // A film's jump: straight to the tick, then one step so the picture shows it (nothing is simulated).
        void SeekFilm(int target)
        {
            replaySeeking = true;
            runner.SetSpeed(0);
            runner.Ask(() => { if (runner.Sim is FilmSource film) film.SeekTo(target - 1); return null; }, _ =>
                runner.Advance(1, () => { replaySeeking = false; runner.SetSpeed(replayPlaying ? replaySpeed : 0); }));
        }

        // Kills by source from the replayed sim's own events (sim c317db1, SourceCounter), started from a keyframe's counts.
        void WatchKills(Dictionary<string, int> from)
        {
            lock (killsLock) { killsNow.Clear(); foreach (var kv in from) killsNow[kv.Key] = kv.Value; }
            runner.Ask(() =>
            {
                if (!(runner.Sim is RealSim real)) return null;
                var counter = new Hollowtide.Game.SourceCounter(real.Sim);
                foreach (var kv in from) counter.KillsBy[kv.Key] = kv.Value;
                real.Watch = events =>
                {
                    counter.Observe(events);
                    lock (killsLock) { foreach (var kv in counter.KillsBy) killsNow[kv.Key] = kv.Value; }
                };
                return null;
            }, _ => { });
        }

        public UiReplay Replay
        {
            get
            {
                if (!replayOn) return null;
                var s = runner.Cur; var v = replayView;
                v.tick = s != null ? s.Tick : 0; v.ticks = replayMeta.ticks; v.tps = Hollowtide.Core.SimTime.TicksPerSecond;
                v.playing = replayPlaying && runner.Speed > 0; v.speed = replaySpeed; v.seeking = replaySeeking;
                v.followHero = CameraFollows != null && CameraFollows();
                v.night = s != null ? s.Day : 0; v.hearthHp = s != null ? s.HearthHp : 0f; v.hearthMax = s != null ? s.HearthMaxHp : 1f;
                v.marks.Clear();
                foreach (var m in replayMarks) v.marks.Add(new UiReplayMark { tick = m.tick, kind = m.kind, label = m.label });
                lock (killsLock) { v.killsBy.Clear(); foreach (var kv in killsNow) v.killsBy[kv.Key] = kv.Value; }
                return v;
            }
        }

        public void ReplayControl(UiReplayCommand c)
        {
            if (!replayOn || c == null) return;
            if (c.speed.HasValue) replaySpeed = Array.IndexOf(ReplaySpeeds, c.speed.Value) >= 0 ? c.speed.Value : replaySpeed;
            if (c.play.HasValue) replayPlaying = c.play.Value;
            if (c.followHero.HasValue) SetCameraFollow?.Invoke(c.followHero.Value);
            if (!replaySeeking) runner.SetSpeed(replayPlaying ? replaySpeed : 0);
            int now = runner.Cur != null ? runner.Cur.Tick : 0;
            if (c.seekTick.HasValue) SeekReplay(c.seekTick.Value);
            else if (c.jumpSeconds.HasValue) SeekReplay(now + Mathf.RoundToInt(c.jumpSeconds.Value * Hollowtide.Core.SimTime.TicksPerSecond));
        }

        // To a tick: forward from here when that is shorter than from a keyframe, else the nearest keyframe at or before it,
        // loaded, then run forward. The clock holds still while it seeks; the picture shows the result.
        void SeekReplay(int target)
        {
            if (replaySeeking) return;
            target = Mathf.Clamp(target, 0, replayMeta.ticks);
            if (filmOn) { SeekFilm(target); return; }
            int now = runner.Cur != null ? runner.Cur.Tick : 0;
            int key = -1;
            // A checkpoint before the target, never on it: the picture is only filled by a tick, so a jump always runs at least one
            // (a record's last checkpoint sits on its last tick; a jump to the end loaded it, ran none and showed the old picture).
            foreach (int k in replayKeys) if (k < target || (target == 0 && k == 0)) key = k;
            bool load = target < now || (key >= 0 && target - key < target - now);
            replaySeeking = true;
            runner.SetSpeed(0);
            void Done() { replaySeeking = false; runner.SetSpeed(replayPlaying ? replaySpeed : 0); }
            if (!load) { runner.Advance(target - now, Done); return; }
            byte[] state;
            try { state = System.IO.File.ReadAllBytes(System.IO.Path.Combine(replayDir, "keys", key + ".state")); }
            catch (Exception e) { Debug.LogError("replay: keyframe " + key + " could not load: " + e.Message); replaySeeking = false; return; }
            var kills = ReplayStore.KillsAt(replayDir, key);
            runner.Ask(() => runner.Sim is RealSim real ? real.LoadKeyframe(state) : "no sim", r =>
            {
                if (!"ok".Equals(r)) { Debug.LogError("replay: keyframe load: " + r); replaySeeking = false; return; }
                WatchKills(kills);
                runner.Advance(target - key, Done);
            });
        }

        // Back to the start menu's replay list: the replay run stays paused behind the menu as its stand-in, never saved.
        public void LeaveReplay(Action done)
        {
            replayOn = false; replaySeeking = false; replayPlaying = false; filmOn = false;
            runner.SetSpeed(0);
            runner.MaxSpeed = 3;
            RunLog.Enabled = true;
            SaveSlot.Held = true;
            MenuUp = true;
            menuContent = null;
            Saved = SaveSlot.Load(MenuContent);
            done?.Invoke();
        }

        // The pause menu's "Back to menu": the run is written now, then held paused behind the menu.
        // 17 Nov (Exit did nothing in his frozen game; Yassine: Exit must never depend on the sim): the save is asked of the sim, but
        // the leaving never waits on it. A stopped game leaves at once, and an answer not back in 2 s leaves without it. Leave runs once
        // and always calls done, whatever throws on the way.
        Action leaveDue; float leaveBy;
        public static int LeftWithoutSave { get; private set; }
        public void SaveAndLeave(Action done)
        {
            bool left = false;
            void Leave()
            {
                if (left) return;
                left = true; leaveDue = null;
                try { runner.SetSpeed(0); SaveSlot.Held = true; MenuUp = true; menuContent = null; Saved = SaveSlot.Load(MenuContent); }
                catch (Exception e) { Debug.LogWarning("exit: leaving anyway: " + e.Message); }
                done?.Invoke();
            }
            bool faulted = runner.Stopped || (SimRunner.Last != null && !SimRunner.Last.GoesOn);
            if (!(runner.Sim is RealSim) || faulted) { if (faulted) { LeftWithoutSave++; Debug.Log("exit: the game had stopped on a fault; leaving without a save"); } Leave(); return; }
            leaveDue = () => { LeftWithoutSave++; Debug.Log("exit: the save did not come back in 2 s; leaving without it"); Leave(); };
            leaveBy = Time.realtimeSinceStartup + 2f;
            runner.Ask(() => runner.Sim is RealSim real ? real.SaveNow() : "no sim", _ => Leave());
        }

        // 18 Nov (ui 75ae674b): the advice line. content/advice.json's rows by id (the sim's trigger); ShowAdvice puts the one the sim
        // fired last into UiState.advice, its line and icon from the row, {side} left for the UI to fill.
        Dictionary<string, (string line, string icon, bool warning)> adviceRows;
        public void ShowAdvice(string id, string side, int tick, Vector2? at)
        {
            if (adviceRows == null)
            {
                adviceRows = new Dictionary<string, (string, string, bool)>();
                try
                {
                    var content = ContentSource.LoadAll();
                    if (content.TryGetValue("advice", out var at2) && JObject.Parse(at2)["advice"] is JArray rows)
                        foreach (var r in rows) if ((string)r["id"] is string rid) adviceRows[rid] = ((string)r["line"], (string)r["icon"], (bool?)r["warning"] == true);
                }
                catch (Exception e) { Debug.LogWarning("advice: content/advice.json not read: " + e.Message); }
            }
            if (string.IsNullOrEmpty(id)) return;
            adviceRows.TryGetValue(id, out var row);
            State.advice = new UiAdvice { id = id, line = row.line ?? id, icon = row.icon, side = side, tick = tick, hasAt = at.HasValue, at = at ?? default, warning = row.warning };   // ui 3c899471: a red plate when content marks it
        }

        // 18 Nov (ui baca5d3e): play time, real seconds while the game runs (not paused, not in a menu, not the held stand-in), kept
        // in play-time.txt beside the save as "<run log name> <seconds>", so a loaded game carries on and a new game starts at 0.
        float playSeconds = -1f, playSavedAt; string playRun;
        void CountPlay()
        {
            string run = ErrorInbox.RunName;
            if (string.IsNullOrEmpty(run) || SaveSlot.Held) { State.playSeconds = playSeconds; return; }
            string file = System.IO.Path.Combine(DataDir.Data, "play-time.txt");
            if (run != playRun)
            {
                playRun = run; playSeconds = 0f;
                try { if (System.IO.File.Exists(file)) { var parts = System.IO.File.ReadAllText(file).Trim().Split(' '); if (parts.Length == 2 && parts[0] == run) float.TryParse(parts[1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out playSeconds); } }
                catch (Exception e) { Debug.LogWarning("play time: not read: " + e.Message); }
            }
            bool running = runner.Speed > 0 && runner.Cur != null && runner.Cur.Speed > 0 && !MenuUp;
            if (running) playSeconds += Time.unscaledDeltaTime;
            if (Time.unscaledTime - playSavedAt > 5f && !TestRun.Muted)
            {
                playSavedAt = Time.unscaledTime;
                try { System.IO.File.WriteAllText(file, run + " " + playSeconds.ToString("F1", System.Globalization.CultureInfo.InvariantCulture)); }
                catch (Exception e) { Debug.LogWarning("play time: not written: " + e.Message); }
            }
            State.playSeconds = playSeconds;
        }

        static List<string> ReqList(JToken t) { var l = new List<string>(); if (t is JArray a) foreach (var x in a) { var id = (string)x; if (!string.IsNullOrEmpty(id)) l.Add(id); } return l; }

        // The menu's Tests row.
        static readonly string[] TestMapIds = { "mountain-hold", "first", "barracks", "testbed", "equilibrium", "test-belt-lab" };   // the belt lab shows once content's map lands (13 Nov night)
        static readonly Dictionary<string, string> TestMapLines = new Dictionary<string, string>
        {
            { "mountain-hold", "The first map: one hold in the hills." }, { "first", "First light, the small starter map." },
            { "barracks", "Everything prebuilt and fed, units from the start." }, { "testbed", "A flat test field." },
            { "equilibrium", "The endless world." },
            { "test-belt-lab", "Try belts: deposits on one side, a storehouse on the other, free building, no enemies." },
        };
        List<UiMenuMap> testMaps;
        public List<UiMenuMap> TestMaps
        {
            get
            {
                if (testMaps != null) return testMaps;
                testMaps = new List<UiMenuMap>();
                foreach (var id in TestMapIds)
                {
                    string title = MapTitle("maps/" + id);
                    if (title != null) testMaps.Add(new UiMenuMap { id = id, name = title, line = TestMapLines[id] });
                }
                return testMaps;
            }
        }

        // A map's own "name" ("Mountain hold"), else its file name; null when the content has no such map. Read once.
        static readonly Dictionary<string, string> mapTitles = new Dictionary<string, string>();
        static string MapTitle(string map)
        {
            if (mapTitles.TryGetValue(map, out var known)) return known;
            string title = null;
            try
            {
                if (ContentSource.LoadAll().TryGetValue(map, out var text))
                    title = JObject.Parse(text)["name"] is JToken n && n.Type == JTokenType.String ? (string)n : GameMaps.Id(map);
            }
            catch (Exception) { title = GameMaps.Id(map); }
            mapTitles[map] = title;
            return title;
        }

        // The top strip's two toggles, kept across launches. The world's sound player reads them.
        public static bool MusicOn => PlayerPrefs.GetInt("musicOn", 1) == 1;
        public static bool SoundsOn => PlayerPrefs.GetInt("soundsOn", 1) == 1;
        public bool IsMusicOn => MusicOn;
        public bool IsSoundsOn => SoundsOn;
        public void SetMusicOn(bool on) { PlayerPrefs.SetInt("musicOn", on ? 1 : 0); PlayerPrefs.Save(); }
        public void SetSoundsOn(bool on) { PlayerPrefs.SetInt("soundsOn", on ? 1 : 0); PlayerPrefs.Save(); }
        // The pause menu's sliders, 0 to 1, on top of the switches: music for the music loops, effects for every
        // other sound. Kept in memory once read, since the sound player asks every frame.
        static float musicLevel = -1f, effectsLevel = -1f;
        public static float MusicLevel => musicLevel >= 0f ? musicLevel : musicLevel = PlayerPrefs.GetFloat("musicVolume", 1f);
        public static float EffectsLevel => effectsLevel >= 0f ? effectsLevel : effectsLevel = PlayerPrefs.GetFloat("effectsVolume", 1f);
        public float MusicVolume => MusicLevel;
        public float EffectsVolume => EffectsLevel;
        public void SetMusicVolume(float v) { musicLevel = Mathf.Clamp01(v); PlayerPrefs.SetFloat("musicVolume", musicLevel); PlayerPrefs.Save(); }
        public void SetEffectsVolume(float v) { effectsLevel = Mathf.Clamp01(v); PlayerPrefs.SetFloat("effectsVolume", effectsLevel); PlayerPrefs.Save(); }

        // Set when a map failed to load and the first map was started instead: one line for the UI.
        public static string LastMapError;
        // The menu's plain line when the map asked for could not be loaded (null when it loaded); ui shows it on the menu.
        public static string MapCannotLoad;
        public string MapLoadProblem => MapCannotLoad;
        bool mapFailedNow;
        // The test menu's "Test: his builds" (14 Nov): the world's watchbuilds scene, his examples built one by one with captions, in this
        // window, the app kept open at the end. Set by MainBoot; null when the world is not up.
        public static Action StartWatch;

        // A building kind's ammo line, by its role (AmmoRule): the snapshot's flag is true for every building. Kept per kind;
        // a stand-in sim with no tables keeps the snapshot's flag.
        readonly Dictionary<string, bool> ammoByKind = new Dictionary<string, bool>();
        bool ShowsAmmo(string kind, bool snapshotSays)
        {
            if (kind == null || !(runner.Sim is RealSim real)) return snapshotSays;
            if (!ammoByKind.TryGetValue(kind, out bool shows))
            {
                var tables = real.Sim.Content.Tables;
                int k = tables.FindBuilding(kind);
                ammoByKind[kind] = shows = k >= 0 && AmmoRule.ShowsAmmo(tables.Buildings[k]);
            }
            return shows;
        }

        // The catalog the UI was bound with; a map change sets its maxRing to the new map's own ring.
        public UiCatalog Catalog { get => catalog; set { catalog = value; if (value != null) RefusedLog.Words = value.Words.Refused; FillLoaded(); } }   // the refused side file holds the screen's own words

        // The admin panel's "Frame cap: 30 / 60" row (docs/PERFORMANCE.md): the frames a second while
        // playing. The world's FrameCap reads it.
        public void SetFrameCap(int fps) => SimRunner.FrameCapFps = fps <= 30 ? 30 : 60;
        public int FrameCap => SimRunner.FrameCapFps;
        UiCatalog catalog;

        // A map's own ring (its "maxRing"), or the fallback when the map does not set one.
        public static int MapRing(string mapName, int fallback)
        {
            var content = ContentSource.LoadAll();
            if (content.TryGetValue(mapName, out var text) && JObject.Parse(text)["maxRing"] is JToken r && r.Type == JTokenType.Integer) return (int)r;
            return fallback;
        }

        public void Restart(Action done)
        {
            mapLabel = null;
            checks.Reset(); routes.Reset(); pointRoutes.Reset(); sideRoutes.Reset(); portRoutes.Reset(); ports.Reset(); sockets.Reset();
            Asked.Clear();
            try { runner.Restart(runner.Seed + 1, () => { FillStatic(); done?.Invoke(); }); }
            catch (Exception e)
            {
                // A map that fails to load must never stall the game, and never quietly become another map (19 Nov, design): back to the
                // menu over the empty stand-in, paused, never saved, with the reason for ui's menu (MapCannotLoad).
                string failed = runner.MapName;
                LastMapError = $"{failed.Replace("maps/", "")} could not load: {e.Message.Split('\n')[0]}";
                MapCannotLoad = "This map cannot be loaded: " + LastMapError;
                Debug.LogError("map load failed, back to the menu: " + LastMapError + "\n" + e);   // the whole exception with its stack (14 Nov: his valley resume said only "Object reference not set")
                mapFailedNow = true;
                runner.MapName = GameMaps.MenuStandIn;
                if (Catalog != null) Catalog.maxRing = MapRing(runner.MapName, 0);
                runner.MaxRing = MapRing(runner.MapName, 0);
                runner.Restart(runner.Seed + 1, () => { FillStatic(); done?.Invoke(); });
            }
        }

        // The phone stick: walk this way (length 0 to 1) until it changes; zero stops.
        public void Steer(Vector2 direction) => runner.Send(new Hollowtide.Game.HeroSteer(new Hollowtide.Core.Vec2(direction.x, direction.y)));

        public void Send(UiCommand command, Action<UiResult> done)
        {
            // Anything sent can change what fits where: old answers go, so a ghost on the spot just
            // built is neutral until the sim answers again, never green from before.
            checks.Clear(); routes.Clear(); pointRoutes.Clear(); sideRoutes.Clear(); sockets.Clear();
            if (command is RestoreLastDusk) { RestoreLastDusk(done); return; }
            if (command is SetSpeed sp) runner.SetSpeed(sp.speed);
            runner.SendFull(command, r =>
            {
                // What the UI's "place" sound should say, read by the sound player while the UI handles the answer.
                PlacedUpgrade = r.ok && command is PlaceWall w && r.upgraded > 0 ? MaterialOf(w.kind) : null;
                PlacedOverBelts = r.ok && command is PlaceBuilding && r.replaced > 0;
                done?.Invoke(r);
                PlacedUpgrade = null;
                PlacedOverBelts = false;
            });
        }

        // Box selection: the building, wall piece and unit ids (the same ids as State) whose middle is inside a
        // screen rectangle, in pixels from the bottom left like Input.mousePosition. Any two corners do, in any
        // order. A wall piece's middle is halfway from from to to. Ruins are in (the UI can leave them out by
        // wrecked). False when there is no camera to look through.
        public bool TryPickInRect(Rect screen, List<int> buildingIds, List<int> wallIds, List<int> unitIds)
        {
            buildingIds.Clear(); wallIds.Clear(); unitIds.Clear();
            var cam = Camera.main;
            if (cam == null) return false;
            var box = Rect.MinMaxRect(Mathf.Min(screen.xMin, screen.xMax), Mathf.Min(screen.yMin, screen.yMax), Mathf.Max(screen.xMin, screen.xMax), Mathf.Max(screen.yMin, screen.yMax));
            var st = State;
            foreach (var b in st.buildings) if (OnScreenIn(cam, box, b.pos, 1f)) buildingIds.Add(b.id);
            foreach (var w in st.walls) if (OnScreenIn(cam, box, (w.from + w.to) * 0.5f, 1f)) wallIds.Add(w.id);
            for (int i = 0; i < st.unitCount; i++) if (OnScreenIn(cam, box, st.units[i].pos, 0.8f)) unitIds.Add(st.units[i].id);
            return true;
        }

        // A single click (design, 10 Nov: left click on an enemy makes the selection attack it): the id of what is
        // under the screen point, enemies first, then units, then buildings, the nearest body on screen within
        // radiusPx pixels of the point (its middle, about a metre up). what is "enemy", "unit" or "building".
        // Only what the fog shows can be picked (the enemy rows are already the visible ones). False when nothing
        // is there or there is no camera.
        public bool TryPickAt(Vector2 screen, out int id, out string what, float radiusPx = 28f)
        {
            id = 0; what = null;
            var cam = Camera.main;
            if (cam == null) return false;
            var st = State;
            if (TryPickEnemy(screen, out id)) { what = "enemy"; return true; }
            float best = radiusPx * radiusPx;
            // Our units by their drawn body too (11 Nov night, the one body box).
            float bestUnit = 1f;
            for (int i = 0; i < st.unitCount; i++)
            {
                var u = st.units[i];
                float score = BodyPicks.ScreenScore(cam, BodyPicks.UnitBox(SimIds.Slot(u.id)) ?? GroundBody(u.pos, 0.8f, 0.4f), screen, 16f);
                if (score < bestUnit) { bestUnit = score; id = u.id; what = "unit"; }
            }
            if (what != null) return true;
            best = Mathf.Max(best, 45f * 45f);   // a building is bigger on screen than a body
            foreach (var b in st.buildings) Nearer(cam, screen, b.pos, 1f, b.id, "building", ref best, ref id, ref what);
            return what != null;
        }

        // The seen enemy whose drawn body is under or near the screen point (Yassine, 11 Nov: the hero could not be
        // told to attack). Its body is the box the World draws (BodyPicks: a flyer high up, a golem's chest), else a
        // body about a metre up on its ground spot; slackPx pixels around the body count too. The nearest on screen
        // wins, as a share of its size, so a click on a small one in front of a big one still takes the small one.
        public bool TryPickEnemy(Vector2 screen, out int id, float slackPx = 16f)
        {
            id = 0;
            var cam = Camera.main;
            if (cam == null) return false;
            var st = State;
            float best = 1f;
            for (int i = 0; i < st.enemyCount; i++)
            {
                var e = st.enemies[i];
                var box = BodyPicks.EnemyBox(SimIds.Slot(e.id)) ?? GroundBody(e.pos, 0.9f, 0.45f);
                float score = BodyPicks.ScreenScore(cam, box, screen, slackPx);
                if (score < best) { best = score; id = e.id; }
            }
            return id != 0;
        }

        // True when the screen point is on or near the hero's drawn body (11 Nov: before, only within 0.9 m of his
        // ground spot). False when he is dead or there is no camera.
        public bool IsOverHero(Vector2 screen, float slackPx = 16f)
        {
            var cam = Camera.main;
            var st = State;
            if (cam == null || st.hero.dead) return false;
            var box = (BodyPicks.Hero != null ? BodyPicks.Hero() : null) ?? GroundBody(st.hero.pos, 0.9f, 0.4f);
            return BodyPicks.ScreenScore(cam, box, screen, slackPx) < 1f;
        }

        static Bounds GroundBody(Vector2 at, float halfHigh, float halfWide)
        {
            float ground = GroundAt != null ? GroundAt(at.x, at.y) : 0f;
            return new Bounds(new Vector3(at.x, ground + halfHigh, at.y), new Vector3(halfWide * 2f, halfHigh * 2f, halfWide * 2f));
        }

        static void Nearer(Camera cam, Vector2 screen, Vector2 at, float above, int candidate, string kind, ref float best, ref int id, ref string what)
        {
            var p = cam.WorldToScreenPoint(new Vector3(at.x, (GroundAt != null ? GroundAt(at.x, at.y) : 0f) + above, at.y));
            if (p.z <= 0f) return;
            float d = (new Vector2(p.x, p.y) - screen).sqrMagnitude;
            if (d < best) { best = d; id = candidate; what = kind; }
        }

        // A double click (design, 10 Nov): every unit, building or visible enemy of this kind whose middle is on
        // the screen now, by id. The kind is the content name ("archer", "knight", "tower_fire"). Units are looked
        // at first, then buildings, then enemies; a name used by both a unit and a building returns both.
        public bool VisibleActorsOfKind(string kind, List<int> into)
        {
            into.Clear();
            var cam = Camera.main;
            if (cam == null || string.IsNullOrEmpty(kind)) return false;
            var all = new Rect(0f, 0f, Screen.width, Screen.height);
            var st = State;
            for (int i = 0; i < st.unitCount; i++) if (st.units[i].kind == kind && OnScreenIn(cam, all, st.units[i].pos, 0.8f)) into.Add(st.units[i].id);
            foreach (var b in st.buildings) if (b.kind == kind && OnScreenIn(cam, all, b.pos, 1f)) into.Add(b.id);
            for (int i = 0; i < st.enemyCount; i++) if (st.enemies[i].kind == kind && OnScreenIn(cam, all, st.enemies[i].pos, 0.9f)) into.Add(st.enemies[i].id);
            return true;
        }

        // Alerts (Yassine, 10 Nov). "spotted": enemies first come into sight, once per group (20 s apart; a day
        // roamer only the first time it is seen). "attack": one of ours (building, wall, belt, unit or the hero) takes
        // damage, at most once per 20 m square every 15 s. Each adds a ping for the screen (UiState.attackPings 8 s,
        // spottedPings 5 s) and raises Alerted ("spotted" or "attack") for the sound player.
        public static event Action<string> Alerted;
        // 19 Nov (ui 0421cdb0): a Range map has no alerts, so none of their sounds either.
        void Alert(string key) { if (!State.rangeMap) Alerted?.Invoke(key); }
        const float SpottedEvery = 20f, AttackEvery = 15f, AttackCell = 20f, AttackPingSeconds = 8f, SpottedPingSeconds = 5f;
        readonly HashSet<int> seenEnemies = new HashSet<int>();
        readonly HashSet<int> seenNow = new HashSet<int>();
        readonly Dictionary<long, float> attackCellAt = new Dictionary<long, float>();
        readonly List<(Vector2 pos, float at, string kind)> attackPingsAt = new List<(Vector2, float, string)>(), spottedPingsAt = new List<(Vector2, float, string)>();
        UiNightHolder holderKept;   // one holder object reused, so the bar gets no new object a frame
        float spottedAt = -999f;
        // The voice (design, 11 Nov night: "they're coming" too often, one lone zombie set it off). The map pings above stay
        // as they are; the voice only speaks for a real attack. "spotted": a group of VoiceGroup or more starts marching on us
        // (their Gathering flags clear within GroupSeconds of each other, or a rift wave that big starts with nobody
        // gathering). "attack": VoiceAttackers or more enemies hit our things within AttackersSeconds. Each is a state, not a
        // timer (Yassine, 11 Nov night: "once the attack started, it should never repeat it until we are no longer attacked"):
        // "attack" speaks once, then waits for CalmSeconds with no hit on our things; "spotted" speaks once per march, then
        // waits until no enemy marches any more (every one dead, gone or gathering again).
        const int VoiceGroup = 8, VoiceAttackers = 3;
        const float GroupSeconds = 3f, AttackersSeconds = 5f, CalmSeconds = 20f;
        bool attackSaid, marchSaid;
        // For ui's chips above the minimap, if it wants them to follow the same state as the voice: true from the moment it spoke until it re-arms.
        public bool AttackAlertOn => attackSaid;
        public bool MarchAlertOn => marchSaid;
        // Every alert that is on now (design, 12 Nov: ui shows one chip per entry and keeps no timers of its own): its kind
        // ("attack", "march", any later one) and where it is on the map. Rebuilt each fill, the same list object.
        public IReadOnlyList<(string kind, Vector2 at)> ActiveAlerts => activeAlerts;
        readonly List<(string kind, Vector2 at)> activeAlerts = new List<(string, Vector2)>();
        Vector2 attackAtLast, marchAtLast;
        float lastHitOnUsAt = -999f;
        readonly HashSet<int> gatheringBefore = new HashSet<int>(), gatheringNow = new HashSet<int>();
        readonly List<float> releasedAt = new List<float>();
        readonly Dictionary<int, float> attackersAt = new Dictionary<int, float>();
        readonly List<int> attackersGone = new List<int>();

        void FillAlerts(RenderSnapshot s, ISimSource sim)
        {
            float now = Time.time;
            // Spotted (11 Nov, Yassine: on the open valley "Incoming" never stopped, the horde gathering on the dead soil
            // being in sight all day): only enemies coming at us count. Never one still gathering (it counts the moment it
            // is released to march), a day roamer only within RoamerNear metres of something of ours, and every marching
            // one once, in sight (on a fogged map that is when it is first seen).
            seenNow.Clear();
            Vector2 firstAt = default; string firstKind = null; bool fresh = false;
            var e = s.Enemies;
            // The voice: who stopped gathering since last frame (released to march), seen or not.
            gatheringNow.Clear();
            for (int i = 0; i < e.High; i++)
            {
                if (!e.Alive[i]) continue;
                int gid = (e.Generation[i] << 20) | (1 << 16) | i;
                if (e.Gathering[i]) gatheringNow.Add(gid);
                else if (gatheringBefore.Contains(gid)) releasedAt.Add(now);
            }
            gatheringBefore.Clear();
            foreach (var gid in gatheringNow) gatheringBefore.Add(gid);
            releasedAt.RemoveAll(at => now - at > GroupSeconds);
            int waveCount = 0;
            foreach (var ev in runner.Events) if (ev.Type == EventTypes.WaveStarted) waveCount = Mathf.Max(waveCount, (int)ev.Other);
            bool marching = releasedAt.Count >= VoiceGroup || (waveCount >= VoiceGroup && gatheringNow.Count == 0);
            if (marching && !marchSaid) { marchSaid = true; releasedAt.Clear(); marchAtLast = MarchCentre(e); Alert("spotted"); }
            if (marchSaid)
            {
                bool anyMarching = false;
                for (int i = 0; i < e.High && !anyMarching; i++) anyMarching = e.Alive[i] && !e.Gathering[i] && e.HomeRadius[i] <= 0f;
                if (!anyMarching) marchSaid = false;
            }
            for (int i = 0; i < e.High; i++)
            {
                if (!e.Alive[i] || !s.Visible(e.X[i], e.Y[i])) continue;
                if (e.Gathering[i]) continue;
                if (e.HomeRadius[i] > 0f && !NearOurs(s, e.X[i], e.Y[i], RoamerNear)) continue;
                int id = (e.Generation[i] << 20) | (1 << 16) | i;
                seenNow.Add(id);
                if (seenEnemies.Contains(id)) continue;
                if (!fresh) { fresh = true; firstAt = new Vector2(e.X[i], e.Y[i]); firstKind = Name(sim.EnemyNames, e.Kind[i]); }
            }
            // A night attacker leaving sight may be spotted again; a roamer stays known.
            seenEnemies.RemoveWhere(id => !seenNow.Contains(id) && !IsRoamer(s, id));
            foreach (var id in seenNow) seenEnemies.Add(id);
            if (fresh && now - spottedAt >= SpottedEvery)
            {
                spottedAt = now;
                spottedPingsAt.Add((firstAt, now, firstKind));
            }
            // Under attack.
            foreach (var ev in runner.Events)
            {
                string what = null;
                if (ev.Type == EventTypes.BuildingDamaged) what = "building";
                else if (ev.Type == EventTypes.Hit)
                {
                    int k = Hollowtide.Core.Ids.Kind(ev.Id);
                    what = k == Hollowtide.Core.Ids.KindUnit ? "unit" : k == Hollowtide.Core.Ids.KindWall ? "wall" : k == Hollowtide.Core.Ids.KindBelt ? "belt" : k == Hollowtide.Core.Ids.KindBuilding ? "building" : null;
                }
                if (what == null) continue;
                lastHitOnUsAt = now;
                attackAtLast = new Vector2(ev.X, ev.Y);
                // Who hits: the attacker on a hit, every enemy aiming at the building on a building's damage.
                if (ev.Type == EventTypes.Hit) { if (SimIds.IsEnemy(ev.Other)) attackersAt[ev.Other] = now; }
                else for (int i = 0; i < e.High; i++) if (e.Alive[i] && e.Target[i] == ev.Id) attackersAt[(e.Generation[i] << 20) | (1 << 16) | i] = now;
                long cell = ((long)Mathf.FloorToInt(ev.X / AttackCell) << 32) ^ (uint)Mathf.FloorToInt(ev.Y / AttackCell);
                if (attackCellAt.TryGetValue(cell, out var last) && now - last < AttackEvery) continue;
                attackCellAt[cell] = now;
                attackPingsAt.Add((new Vector2(ev.X, ev.Y), now, what));
            }
            attackersGone.Clear();
            foreach (var kv in attackersAt) if (now - kv.Value > AttackersSeconds) attackersGone.Add(kv.Key);
            foreach (var id in attackersGone) attackersAt.Remove(id);
            if (attackSaid && now - lastHitOnUsAt >= CalmSeconds) attackSaid = false;
            if (attackersAt.Count >= VoiceAttackers && !attackSaid) { attackSaid = true; Alert("attack"); }
            // Aerial attack (19 Nov, Yassine via design: "Aerial attack spotted", bats and kites alike): a flyer has picked a building
            // of ours (sim's Enemies.Chase, 0ea600bc). On while any does, at the middle of those flyers; the voice at most every 6 s,
            // and only when a flyer newly picks one.
            var fl = sim.EnemyFlying;
            airNow.Clear(); Vector2 airSum = default;
            if (fl != null)
                for (int i = 0; i < e.High; i++)
                {
                    if (!e.Alive[i] || e.Kind[i] < 0 || e.Kind[i] >= fl.Count || !fl[e.Kind[i]]) continue;
                    int c = e.Chase[i];
                    if (c == 0 || Hollowtide.Core.Ids.Kind(c) != Hollowtide.Core.Ids.KindBuilding) continue;
                    airNow.Add((e.Generation[i] << 20) | (1 << 16) | i);
                    airSum += new Vector2(e.X[i], e.Y[i]);
                }
            bool airFresh = false;
            foreach (var id in airNow) if (!airBefore.Contains(id)) airFresh = true;
            airBefore.Clear();
            foreach (var id in airNow) airBefore.Add(id);
            if (airNow.Count > 0) airAtLast = airSum / airNow.Count;
            if (airFresh && now - airSaidAt >= AirEvery) { airSaidAt = now; Alert("air"); }
            // Boss (19 Nov, Yassine via design: "<Boss name> is coming. Get ready"; sim 8de1285d rules 75): "boss_coming" from the dusk
            // before its night (BossComing 149, at the hearthfire: the sim gives no entry point) until it appears, then "boss_here" at
            // the boss while it lives (BossArrived 150). Each spoken once when it starts.
            bossComing = s.BossComing >= 0 && sim.EnemyNames != null && s.BossComing < sim.EnemyNames.Count ? sim.EnemyNames[s.BossComing] : null;   // its kind id (ui looks up the picture and words)
            foreach (var ev in runner.Events)
            {
                if (ev.Type == (int)Hollowtide.Game.EventType.BossComing) { bossComingAt = new Vector2(ev.X, ev.Y); bossComingOn = true; Alert("boss_coming"); }
                else if (ev.Type == (int)Hollowtide.Game.EventType.BossArrived) { bossHereId = ev.Id; bossComingOn = false; Alert("boss_here"); }
                // Blood moon (sim b140b71a rules 77, ui 0fa94b62): FullMoonRose with Kind 3 at dusk, on until the day comes.
                else if (ev.Type == 146 && ev.Kind == 3) { bloodMoonOn = true; bloodMoonAt = new Vector2(s.HearthX, s.HearthY); moonTonight = 3; }
                else if (ev.Type == EventTypes.PhaseChanged && ev.Kind == 0) { bloodMoonOn = false; moonTonight = 0; }
                if (ev.Type == 146 && ev.Kind == 2) moonTonight = 2;
            }
            if (bossComing == null) bossComingOn = false;
            bool bossHere = false; Vector2 bossAt = default;
            if (bossHereId != 0)
            {
                int bs = SimIds.Slot(bossHereId);
                if (bs >= 0 && bs < e.High && e.Alive[bs] && ((e.Generation[bs] << 20) | (1 << 16) | bs) == bossHereId) { bossHere = true; bossAt = new Vector2(e.X[bs], e.Y[bs]); }
                else bossHereId = 0;
            }
            activeAlerts.Clear();
            if (bossComingOn) activeAlerts.Add(("boss_coming", bossComingAt));
            if (bloodMoonOn) activeAlerts.Add(("blood_moon", bloodMoonAt));
            if (bossHere) activeAlerts.Add(("boss_here", bossAt));
            if (airNow.Count > 0) activeAlerts.Add(("air", airAtLast));
            if (attackSaid) activeAlerts.Add(("attack", attackAtLast));
            if (marchSaid) activeAlerts.Add(("march", marchAtLast));
            Ages(attackPingsAt, State.attackPings, AttackPingSeconds, now, attackSaid);   // the last one stays while the attack lasts (ui's Home jump)
            Ages(spottedPingsAt, State.spottedPings, SpottedPingSeconds, now);
        }

        const float RoamerNear = 25f, AirEvery = 6f;
        // 19 Nov (ui c23238dc, the guided opening's tower step): the centre of every tile enemies walk on toward the fire, from every rift,
        // from the snapshot's roads (sim's EnemyRoad polylines, made again only when the roads change): each one sampled every half metre
        // and snapped to its tile. Rebuilt when the snapshot hands a new road list.
        public IReadOnlyList<Vector2> RoadCells
        {
            get
            {
                var roads = runner.Cur?.Roads;
                if (roads == null) return null;
                if (!ReferenceEquals(roads, roadCellsFrom))
                {
                    roadCellsFrom = roads; roadCells.Clear();
                    var seen = new HashSet<Vector2>();
                    foreach (var road in roads)
                        for (int i = 1; i < road.Count; i++)
                        {
                            var a = new Vector2(road[i - 1].x, road[i - 1].y); var b = new Vector2(road[i].x, road[i].y);
                            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b) / 0.5f));
                            for (int k = 0; k <= steps; k++) { var c = RealSim.SnapTile(Vector2.Lerp(a, b, k / (float)steps)); if (seen.Add(c)) roadCells.Add(c); }
                        }
                }
                return roadCells;
            }
        }
        object roadCellsFrom; readonly List<Vector2> roadCells = new List<Vector2>();

        // 19 Nov (ui 8669475f, sim db48cc5d): the plain game's day checklist, rows from the snapshot (camps, towers, link, tonight by the
        // first day; level_up after night 1 with the core's bill as its price). "tonight" is a note, not ticked. Null when there are none.
        public IReadOnlyList<UiCheck> DayChecklist
        {
            get
            {
                var s = runner.Cur;
                if (s == null || s.ChecklistCount <= 0) return null;
                if (s.Tick == dayChecksTick && dayChecks.Count > 0) return dayChecks;   // made once per tick, not per read (snapshots are reused objects)
                dayChecksTick = s.Tick;
                var sim = runner.Sim;
                dayChecks.Clear();
                for (int i = 0; i < s.ChecklistCount && i < RenderSnapshot.MaxChecklist; i++)
                {
                    var c = new UiCheck { id = s.ChecklistId[i], done = s.ChecklistDone[i], why = s.ChecklistWhy[i] ?? "", ticks = s.ChecklistId[i] != "tonight" };
                    if (c.id == "level_up" && s.BillCount > 0)
                    {
                        c.need = new Dictionary<string, int>();
                        for (int b = 0; b < s.BillCount; b++) { var item = Name(sim.ItemNames, s.BillItem[b]); if (item != null) c.need[item] = s.BillAsked[b]; }
                    }
                    dayChecks.Add(c);
                }
                return dayChecks;
            }
        }
        readonly List<UiCheck> dayChecks = new List<UiCheck>(); int dayChecksTick = -1;

        // The boss coming tonight (its enemy kind id) from the dusk before until dawn, null when none (sim's snapshot BossComingName).
        public string BossComing => bossComing;
        string bossComing; bool bossComingOn; Vector2 bossComingAt; int bossHereId;
        bool bloodMoonOn; Vector2 bloodMoonAt;
        // 19 Nov (ui: the moon tile in place of the screen disc): 2 full moon, 3 blood moon, from FullMoonRose at dusk until day; 0 otherwise.
        int moonTonight;
        // The snapshot's own Moon at dusk and night covers a resumed game (no event replayed); the event path stays for the dusk it rises.
        // 19 Nov (ui ee5ab6cf, for his F12 shots): the camera's pose as Jump takes it back: focus, yaw, distance.
        public static System.Func<string> Pose;
        public string CameraPose => Pose?.Invoke();
        public int MoonTonight { get { var s = runner?.Cur; return s != null && s.Phase >= 1 && s.Moon >= 2 ? s.Moon : moonTonight; } }
        readonly HashSet<int> airNow = new HashSet<int>(), airBefore = new HashSet<int>();
        Vector2 airAtLast; float airSaidAt = -999f;

        // Where a march is: the middle of the enemies walking at us (not gathering, not roamers).
        static Vector2 MarchCentre(Movers e)
        {
            Vector2 sum = default; int n = 0;
            for (int i = 0; i < e.High; i++) if (e.Alive[i] && !e.Gathering[i] && e.HomeRadius[i] <= 0f) { sum += new Vector2(e.X[i], e.Y[i]); n++; }
            return n > 0 ? sum / n : default;
        }

        // Something of ours within reach metres: the fire, the hero or a standing building.
        static bool NearOurs(RenderSnapshot s, float x, float y, float reach)
        {
            float r2 = reach * reach;
            if (Sq(x - s.HearthX, y - s.HearthY) < r2 || Sq(x - s.HeroX, y - s.HeroY) < r2) return true;
            for (int b = 0; b < s.BuildingCount; b++)
                if (!s.BuildingWrecked[b] && Sq(x - s.BuildingX[b], y - s.BuildingY[b]) < r2) return true;
            return false;
        }

        static float Sq(float dx, float dy) => dx * dx + dy * dy;

        static bool IsRoamer(RenderSnapshot s, int id)
        {
            int slot = id & 0xFFFF;
            return slot < s.Enemies.High && s.Enemies.Alive[slot] && s.Enemies.HomeRadius[slot] > 0f;
        }

        static void Ages(List<(Vector2 pos, float at, string kind)> from, List<UiPing> into, float keep, float now, bool keepLast = false)
        {
            var last = from.Count > 0 ? from[from.Count - 1] : default;
            from.RemoveAll(p => now - p.at > keep);
            if (keepLast && from.Count == 0 && last.kind != null) from.Add(last);
            into.Clear();
            foreach (var p in from) into.Add(new UiPing { pos = p.pos, age = now - p.at, kind = p.kind });
        }

        // The ground height at a map point, set by the world (Ground.At), so a thing on a hill is boxed where it is drawn.
        public static Func<float, float, float> GroundAt;

        // The sim's IdleReason name ("NoAmmo", "WrongAmmo"...), null when working (11 Nov night, ui's words). Names cached, no string per frame.
        static readonly string[] idleNames = BuildIdleNames();
        static string[] BuildIdleNames() { var n = new string[256]; foreach (Hollowtide.Core.IdleReason r in Enum.GetValues(typeof(Hollowtide.Core.IdleReason))) if (r != Hollowtide.Core.IdleReason.None) n[(byte)r] = r.ToString(); return n; }
        static string IdleName(byte v) => idleNames[v];

        static bool OnScreenIn(Camera cam, Rect box, Vector2 at, float above)
        {
            var p = cam.WorldToScreenPoint(new Vector3(at.x, (GroundAt != null ? GroundAt(at.x, at.y) : 0f) + above, at.y));
            return p.z > 0f && box.Contains(new Vector2(p.x, p.y));
        }

        // Set only while the UI handles a command's answer: a wall line that turned weaker pieces into this
        // material ("plank" or "stone"), and a building spliced onto a belt line (sim f17f0da) that took the place of
        // belt pieces (their refund).
        public static string PlacedUpgrade;
        public static bool PlacedOverBelts;
        // Content's wall kinds are palisade, plank, stone and gate, gate_plank, gate_stone.
        // A wall kind's material from the sim (State.WallMaterial, sim a08df40: "wood", "plank" or "stone"), not from its name's
        // suffix (the sweep of 12 Nov).
        string MaterialOf(string kind) => kind == null ? null : runner.Sim is RealSim real ? real.Sim.State.WallMaterial(kind) : null;

        // The UI's node list follows the live nodes: a tree cleared or sprouted changes the set.
        int nodeSig;
        void FillNodes(RenderSnapshot s)
        {
            nodeSig = s.NodeSig; nodeLevel = s.HearthLevel;
            State.nodes.Clear();
            // The core level its ore opens at (content's item level, 11 Nov), 0 once open: refilled when the fire levels up.
            var content = runner.Sim is RealSim real ? real.Sim.Content : null;
            for (int i = 0; i < s.NodeCount; i++)
            {
                int open = 0;
                if (content != null && s.NodeKind[i] != null && content.NodeItem.TryGetValue(s.NodeKind[i], out int item) && item >= 0 && item < content.Tables.ItemLevel.Length)
                {
                    int level = content.Tables.ItemLevel[item];
                    if (level > s.HearthLevel) open = level;
                }
                State.nodes.Add(new UiNode { id = s.NodeId[i], kind = s.NodeKind[i], pos = new Vector2(s.NodeX[i], s.NodeY[i]), radius = s.NodeRadius[i], remaining = s.NodeAmount[i], openLevel = open,
                    // The resource card (sim df9d383): the most it holds, a deposit that never runs out, and the mines digging it of the
                    // most allowed (a tree takes no mine: 0, as State.NodeInfo says).
                    maxRemaining = Mathf.RoundToInt(s.NodeMaxAmount[i]), unlimited = s.NodeUnlimited[i], mines = s.NodeMines[i],
                    mineCap = s.NodeKind[i] == "woods" ? 0 : s.NodeMineCap });
            }
        }
        int nodeLevel = -1;

        // Id to row of the snapshot's site rows, this frame.
        readonly Dictionary<int, int> siteRow = new Dictionary<int, int>();
        bool nodesOnSite;

        void FillSites(RenderSnapshot s)
        {
            var st = State;
            siteRow.Clear();
            st.sites.Clear();
            for (int i = 0; i < s.SiteCount; i++)
            {
                siteRow[s.SiteId[i]] = i;
                st.sites.Add(new UiSite { id = s.SiteId[i], down = s.SiteDown[i], progress = s.SiteProgress[i] });
            }
            // The hero walking changes what is in reach, so an old Too far answer must not stand.
            if (s.BuildRadius > 0f)
            {
                var tile = new Vector2Int(Mathf.FloorToInt(s.HeroX), Mathf.FloorToInt(s.HeroY));
                if (tile != heroSpot) { heroSpot = tile; checks.Stale(); }   // asked again at once, the old answer shown meanwhile (never blanked)
            }
            // The nodes stay put between changes, so they are walked only while a tree is coming down, and once after.
            bool nodes = false;
            for (int i = 0; i < s.SiteCount && !nodes; i++) nodes = s.SiteTree[i];
            if (nodes || nodesOnSite)
                foreach (var n in st.nodes) { Site(n.id, out bool rising, out float up, out float down); n.rising = rising; n.buildProgress = up; n.takeDownProgress = down; }
            nodesOnSite = nodes;
        }
        Vector2Int heroSpot = new Vector2Int(int.MinValue, int.MinValue);

        void Site(int id, out bool rising, out float up, out float down)
        {
            rising = false; up = 1f; down = 0f;
            if (!siteRow.TryGetValue(id, out int i)) return;
            var s = runner.Cur;
            if (s.SiteDown[i]) down = s.SiteProgress[i];
            else { rising = true; up = s.SiteProgress[i]; }
        }

        // The hero's build circle, or the Hearthfire's while he is dead, then each outpost that has risen. Empty when the circle is off.
        void FillBuildCircles(RenderSnapshot s)
        {
            var st = State;
            st.buildRadiusTiles = s.BuildRadius;
            st.buildCircles.Clear();
            if (s.BuildRadius <= 0f) return;
            bool dead = s.HeroState == RenderSnapshot.HeroDead;
            st.buildCircles.Add(new UiBuildCircle { pos = new Vector2(s.BuildCentreX, s.BuildCentreY), radius = s.BuildRadius * Hollowtide.Game.GameContent.TileSize });   // the sim's own centre and radius now (sim 84e85c0: the hero, or the Hearthfire while he is dead; 9 tiles at night, 40 by day)
            for (int i = 0; i < s.BuildingCount; i++)
                if (Name(runner.Sim.BuildingNames, s.BuildingKind[i]) == "outpost" && !s.BuildingWrecked[i] && !s.BuildingRising[i])
                    st.buildCircles.Add(new UiBuildCircle { pos = new Vector2(s.BuildingX[i], s.BuildingY[i]), radius = s.OutpostReveal });
        }

        // What finished coming down since the last frame, each with what it gave back: the sim sends one
        // PileAdded per item with the thing's id just before TakeDownDone. Walking back stops at the
        // previous TakeDownDone, because several things can finish in one tick.
        void FillTakenDown(ISimSource sim)
        {
            var list = State.takenDown;
            list.Clear();
            var events = runner.Events;
            for (int i = 0; i < events.Count; i++)
            {
                var ev = events[i];
                if (ev.Type != EventTypes.TakeDownDone) continue;
                var done = new UiTakenDown { id = ev.Id, pos = new Vector2(ev.X, ev.Y), refund = new Dictionary<string, int>() };
                for (int k = i - 1; k >= 0 && events[k].Type != EventTypes.TakeDownDone; k--)
                {
                    var row = events[k];
                    if (row.Type != EventTypes.PileAdded || row.Id != ev.Id) continue;
                    string item = Name(sim.ItemNames, row.Kind);
                    if (item == null) continue;
                    done.refund.TryGetValue(item, out int have);
                    done.refund[item] = have + row.Other;
                }
                list.Add(done);
            }
        }

        // Called once per frame by the Main scene, after the runner took its snapshot for the frame.
        // The UI's per-frame refresh, timed for PerfLog's "ui_bridge" part (14 Nov).
        public void Refresh()
        {
            long t0 = System.Diagnostics.Stopwatch.GetTimestamp();
            try { RefreshNow(); FillPerf(); }
            finally { PerfLog.Add(PerfLog.Part.UiBridge, System.Diagnostics.Stopwatch.GetTimestamp() - t0); }
        }

        // ui's perf panel (ui 1be819b): PerfLog's latest 5 s sample.
        void FillPerf()
        {
            var l = PerfLog.Latest; var p = State.perf;
            if (p == null) return;
            p.frameMs = l.FrameMs; p.frameP95Ms = l.FrameP95Ms; p.frameWorstMs = l.FrameWorstMs; p.fps = l.Fps;
            p.simStepMs = l.SimStepMs; p.simWorstMs = l.SimWorstMs; p.behindTicks = l.BehindTicks;
            p.monoHeapMb = l.MonoHeapMb; p.rssMb = l.RssMb; p.cpuPercent = l.CpuPercent;
            p.beltItems = l.BeltItems; p.enemies = l.Enemies; p.instances = l.Instances; p.slowest = l.Slowest;
        }

        // 17 Nov, the fault banner (ui b943ccdc): the runner's last fault in the UI's words; the same UiFault while it is the same fault.
        SimRunner.Fault faultShown; UiFault faultUi;
        void FillFault()
        {
            var f = SimRunner.Last;
            if (f == null) { State.fault = null; faultShown = null; return; }
            if (f != faultShown) { faultShown = f; faultUi = new UiFault { what = f.What, goesOn = f.GoesOn, reported = f.Reported, tick = f.Tick, at = f.At }; }
            State.fault = faultUi;
        }

        // "Back to the last dusk": the newest kept dusk of this game, gone to like the live link's goto_night, then the sim ticks again.
        public void RestoreLastDusk(Action<UiResult> done = null)
        {
            var kept = NightTrialsView.Now.KeptDusks;
            if (kept == null || kept.Count == 0) { done?.Invoke(UiResult.No("no_dusk_kept")); return; }
            int n = kept[0]; foreach (var k in kept) if (k > n) n = k;
            if (runner.Stopped) runner.Resume();
            runner.Ask(() => runner.Sim is RealSim real && real.Sim != null ? (object)real.Sim.Apply(new Hollowtide.Game.GotoNight(n, null, 0)) : null,
                res =>
                {
                    if (res is Hollowtide.Game.Result x && x.Ok) { SimRunner.ClearFault(); runner.SetSpeed(Mathf.Max(1, runner.Speed)); done?.Invoke(new UiResult { ok = true }); }
                    else done?.Invoke(UiResult.No(res is Hollowtide.Game.Result y ? y.Reason : "no_game"));
                });
        }

        void RefreshNow()
        {
            if (leaveDue != null && Time.realtimeSinceStartup >= leaveBy) leaveDue();
            PollContinue();
            PollReveal();
            FillFault();
            CountPlay();
            if (Catalog != null && runner.Cur != null) Catalog.heroBoostRadius = runner.Cur.HeroAuraRadius;
            // sim 842ef9e6 (ui's door marks while laying a belt): the base's door tiles, the middle of each door's outer edge.
            if (runner.Cur != null && State.doors != null)
            {
                var dc = runner.Cur;
                if (State.doors.Count != dc.DoorCount) { State.doors.Clear(); for (int d = 0; d < dc.DoorCount; d++) State.doors.Add(new UiDoor()); }
                for (int d = 0; d < dc.DoorCount; d++) { State.doors[d].pos = new Vector2(dc.DoorX[d], dc.DoorY[d]); State.doors[d].side = dc.DoorSide[d]; State.doors[d].building = dc.DoorBuilding[d]; }
            }
            // 18 Nov (ui 12010e84): the laid trap rows, for their facing arrows while a trap is in hand. Facing and turning wait on sim's
            // trap facing (-1 and false until then).
            if (runner.Cur != null && State.traps != null)
            {
                var tc = runner.Cur;
                var trapKinds = runner.Sim is RealSim rsT ? rsT.Sim.Content.Tables.Traps : null;
                while (State.traps.Count > tc.TrapCount) State.traps.RemoveAt(State.traps.Count - 1);
                while (State.traps.Count < tc.TrapCount) State.traps.Add(new UiTrap());
                for (int i = 0; i < tc.TrapCount; i++)
                {
                    var tr = State.traps[i]; int k = tc.TrapKind[i];
                    tr.id = tc.TrapId[i];
                    tr.kind = trapKinds != null && k >= 0 && k < trapKinds.Count ? trapKinds[k].Name : null;
                    tr.from = new Vector2(tc.TrapFromX[i], tc.TrapFromY[i]); tr.to = new Vector2(tc.TrapToX[i], tc.TrapToY[i]);
                    tr.charges = tc.TrapCharges[i]; tr.maxCharges = tc.TrapChargesMax[i];
                    tr.facing = tc.TrapFacing[i]; tr.canTurn = false;   // sim e56ecf30; no turn command yet
                }
            }
            // 18 Nov (sim 7783134f, ui 4c0df269): the wall ruins, clickable to restore or take away.
            if (runner.Cur != null && State.wallRuins != null)
            {
                var rc = runner.Cur;
                while (State.wallRuins.Count > rc.RuinCount) State.wallRuins.RemoveAt(State.wallRuins.Count - 1);
                while (State.wallRuins.Count < rc.RuinCount) State.wallRuins.Add(new UiWallRuin());
                var ruinKinds = runner.Sim.WallNames;
                for (int i = 0; i < rc.RuinCount; i++)
                {
                    var wr = State.wallRuins[i]; int k = rc.RuinKind[i];
                    wr.id = rc.RuinId[i];
                    wr.kind = ruinKinds != null && k >= 0 && k < ruinKinds.Count ? ruinKinds[k] : null;
                    wr.from = new Vector2(rc.RuinFromX[i], rc.RuinFromY[i]); wr.to = new Vector2(rc.RuinToX[i], rc.RuinToY[i]);
                }
            }
            // 18 Nov (sim 1936d193): advice the sim fired this frame (AdviceFired), the last one shown.
            foreach (var ev in runner.Events)
            {
                if (ev.Type == (int)Hollowtide.Game.EventType.RiftWoke)
                {
                    // ui 3c899471: the rift that woke, on the red warning plate, Find on the rift. The line from advice.json's
                    // "rift_woke" row when content writes one ({side} filled by the UI), else plain words.
                    string wside = ev.Kind == 0 ? "north" : ev.Kind == 1 ? "east" : ev.Kind == 2 ? "south" : ev.Kind == 3 ? "west" : null;
                    ShowAdvice("rift_woke", wside, runner.Cur != null ? runner.Cur.Tick : 0, new Vector2(ev.X, ev.Y));
                    if (State.advice != null) { State.advice.warning = true; if (State.advice.line == "rift_woke") State.advice.line = "The {side} rift has woken. Monsters will come from it tonight."; }
                    continue;
                }
                if (ev.Type != (int)Hollowtide.Game.EventType.AdviceFired) continue;
                // sim 779b2307, rules 57: the Id indexes the running sim's own list (advice.json's ids), not the fixed one.
                var ids = runner.Sim is RealSim rsim && rsim.Sim != null ? rsim.Sim.AdviceIdList : null;
                string aid = ids != null && ev.Id >= 0 && ev.Id < ids.Count ? ids[ev.Id] : null;
                string side = ev.Kind == 0 ? "north" : ev.Kind == 1 ? "east" : ev.Kind == 2 ? "south" : ev.Kind == 3 ? "west" : null;
                var hearthAt = runner.Cur != null ? new Vector2(runner.Cur.HearthX, runner.Cur.HearthY) : new Vector2(float.NaN, float.NaN);
                var place = new Vector2(ev.X, ev.Y);
                ShowAdvice(aid, side, runner.Cur != null ? runner.Cur.Tick : 0, Vector2.Distance(place, hearthAt) > 0.5f ? place : (Vector2?)null);
            }
            var s = runner.Cur;
            if (s != null && TutorialRun && s.TutWantsRealGame) StartGame("play");
            if (s != null && s.NodeSig != 0 && (s.NodeSig != nodeSig || s.HearthLevel != nodeLevel)) FillNodes(s);
            var sim = runner.Sim;
            var st = State;
            FillTakenDown(sim);
            FillSites(s);
            if (s != null) FillAlerts(s, sim);
            // What came in by belt lately, per building (storehouses show it; items, each once).
            foreach (var ev in runner.Events)
                if (ev.Type == EventTypes.ItemArrived)
                {
                    if (!arrived.TryGetValue(ev.Id, out var list)) arrived[ev.Id] = list = new List<(string, float)>();
                    list.RemoveAll(x => Time.time - x.Item2 > ArrivingSeconds);
                    var item = Name(sim.ItemNames, ev.Kind);
                    if (item != null) list.Add((item, Time.time));
                }
            st.clock.day = s.Day;
            st.clock.dayHeld = s.DayHeld;   // sim 2eda74b2: day 1 held by the opening, no clock (ui ffc59fbb)
            st.clock.phase = (UiPhase)s.Phase;
            st.clock.secondsLeftInPhase = s.SecondsLeftInPhase;
            st.endlessPile = s.EndlessPile;
            // 16 Nov, night trials (sim da11eec, ui 0b0c61e): copied twice a second off the sim's thread (NightTrialsView); a new result
            // is a new object, since ui's end of night panel opens on that change.
            var nt = NightTrialsView.Now;
            st.attempt = nt.Attempt; st.nightTrialsOn = nt.On; st.canRetryNight = nt.CanRetry; st.waitingRetry = nt.Waiting;
            // The abbey without end (sim a6de28c): nights survived, and the run's score for the end screen (a new object when it changes).
            st.nightsSurvived = nt.NightsSurvived;
            // Sim f0ec112 (ui 97fafc5): the night strip's live numbers.
            st.nightEnemiesLeft = nt.EnemiesLeft; st.dayAttackLeft = nt.DayAttackLeft; st.nightCapSecondsLeft = nt.CapSecondsLeft;
            st.daySize = nt.DaySize; st.nightSize = nt.NightSize;
            st.walkingToBuild = nt.WalkingToBuild; st.buildQueue = nt.BuildQueue;   // sim 338ab6d, ui c0b10c4: the copy is a new list each poll
            // ui's list is rebuilt only when the jobs change (counts or count of jobs), so the strip does not churn every half second.
            if (st.toCome.Count != nt.ToCome.Count) { st.toCome.Clear(); foreach (var _ in nt.ToCome) st.toCome.Add(new UiComing()); }
            for (int i = 0; i < nt.ToCome.Count; i++) { var j = nt.ToCome[i]; var cm = st.toCome[i]; cm.rift = j.rift; cm.kind = j.kind; cm.count = j.count; cm.seconds = j.seconds; }
            if (!nt.HasScore) st.score = null;
            else if (st.score == null || st.score.nightsSurvived != nt.ScoreNights || st.score.won != nt.ScoreWon)
                st.score = new UiRunScore { nightsSurvived = nt.ScoreNights, secondsInLastNight = nt.ScoreSeconds, fireHpAtLastDawn = nt.ScoreFireHp, won = nt.ScoreWon };
            if (nt.ResultNight < 0) st.nightResult = null;
            else if (st.nightResult == null || st.nightResult.night != nt.ResultNight || st.nightResult.attempt != nt.ResultAttempt || st.nightResult.lost != nt.ResultLost)
                st.nightResult = new UiNightResult
                {
                    night = nt.ResultNight, attempt = nt.ResultAttempt, lost = nt.ResultLost, seconds = nt.Seconds, fireHpLost = nt.FireHpLost, fireHpMax = nt.FireHpMax,
                    killsBy = new Dictionary<string, int>(nt.KillsBy), through = new Dictionary<string, int>(nt.Through),
                    heroDeaths = nt.HeroDeaths, wallsLost = nt.WallsLost, buildingsLost = nt.BuildingsLost,
                    damageBy = new Dictionary<string, int>(nt.DamageBy), damageTotal = nt.DamageTotal, hitsBlocked = nt.HitsBlocked,   // sim 2ebb3e5
                    endedBy = nt.EndedBy, leftAtEnd = new Dictionary<string, int>(nt.LeftAtEnd),   // sim f0ec112
                    damageTakenFire = nt.DamageTakenFire, damageTakenWalls = nt.DamageTakenWalls, damageTakenBuildings = nt.DamageTakenBuildings, damageTakenUnits = nt.DamageTakenUnits,
                };
            st.clock.seasonName = s.SeasonName; st.clock.seasonCount = s.SeasonCount; st.clock.nightCount = s.NightsInRun;
            // The runner's pace, not the snapshot's: a pause stops the ticks, so the sim's own speed would
            // keep saying 1x for the whole pause (the 8 Nov "stall"). So Space after a pause sends play.
            st.clock.speed = runner.Speed;
            st.result = (UiRunResult)s.Outcome;

            var names = sim.ItemNames;
            for (int i = 0; i < names.Count && i < s.Pile.Length; i++) if (!RetiredItems.Contains(names[i])) st.pile[names[i]] = s.Pile[i];   // 15 Nov: a retired item (plank) never reaches the pile strip or menu

            st.hearthfire.id = s.HearthId;
            st.hearthfire.unitCap = s.HearthUnitCap;
            st.hearthfire.lightRadius = s.HearthReveal;
            st.spawnBatchSeconds = Mathf.RoundToInt(s.SpawnBatchSeconds);
            var tut = st.tutorial;
            tut.active = s.TutActive; tut.done = s.TutDone; tut.stalled = s.TutStalled; tut.finished = s.TutFinished; tut.wantsRealGame = s.TutWantsRealGame; tut.hasSpot = s.TutHasSpot; tut.isLine = s.TutIsLine;
            tut.step = s.TutStep; tut.steps = s.TutSteps; tut.text = s.TutText; tut.say = s.TutSay; tut.helperText = s.TutHelperText; tut.touchText = s.TutTouchText; tut.helperTouchText = s.TutTouchHelperText; tut.barKind = s.TutBarKind; tut.helperKind = s.TutHelperKind; tut.helperKey = s.TutHelperKey; tut.helperUi = s.TutHelperUi; tut.hasPlace = NightTrialsView.Now.TutHasPlace; tut.place = new Vector2(NightTrialsView.Now.TutPlaceX, NightTrialsView.Now.TutPlaceY);   // sim 19c584d   // 16 Nov, the hero tutorial's keycaps and arrows (sim bacb9c1)
            tut.bar.Clear();
            if (s.TutBar != null) tut.bar.AddRange(s.TutBar);
            tut.spot = new Vector2(s.TutSpotX, s.TutSpotY); tut.from = new Vector2(s.TutFromX, s.TutFromY); tut.to = new Vector2(s.TutToX, s.TutToY);
            // The guided start (sim 425fc3f).
            tut.allow.Clear();
            if (s.TutAllow != null) tut.allow.AddRange(s.TutAllow);
            tut.lookAt = s.TutLookAt; tut.tiles = s.TutTiles; tut.button = s.TutButton ?? ""; tut.why = s.TutWhy ?? "";   // sim 6dcccc89: "too_far_from_road" on a towerCovers step (ui dc9f0709)
            tut.spots.Clear(); foreach (var sp in s.TutSpots) tut.spots.Add(new Vector2(sp.x, sp.y));
            tut.spotsKind = string.IsNullOrEmpty(s.TutSpotsKind) ? null : s.TutSpotsKind; tut.opening = s.TutOpening;
            tut.demoKind = string.IsNullOrEmpty(s.TutDemoKind) ? null : s.TutDemoKind;   // sim a1f329fe: the step's demonstration (ui 92eed6ef)
            tut.demoLine.Clear(); foreach (var dp in s.TutDemoLine) tut.demoLine.Add(new Vector2(dp.x, dp.y));   // sim 2eda74b2: up to 3 places the step suggests (ui cf9f6373)
            tut.game = s.TutGame; tut.games = s.TutGames; tut.nextGame = s.TutNextGame;
            tut.gameId = s.TutGameId; tut.nextGameId = s.TutNextGameId; tut.nextMap = s.TutNextMap;
            tut.beltLine.Clear(); foreach (var p in s.TutBeltLine) tut.beltLine.Add(new Vector2(p.x, p.y));
            tut.mission = s.TutMission; tut.missionText = s.TutMissionText; tut.missionCount = s.TutMissionCount; tut.missionTotal = s.TutMissionTotal; tut.missionDone = s.TutMissionDone;
            // The sim holds each step on screen for stepShowSeconds itself (sim ffb616d): the screen adds no hold of its own.
            tut.missionMinShow = 0f;
            st.hearthfire.bill.Clear();
            for (int i = 0; i < s.BillCount; i++) st.hearthfire.bill.Add(new UiBillLine { item = Name(sim.ItemNames, s.BillItem[i]), count = s.BillAsked[i], delivered = s.BillDelivered[i] });   // 15 Nov: planks retired, fromPlanks no longer set
            st.hearthfire.nextUnitCap = 0;
            if (runner.Sim is RealSim growing)
                foreach (var level in growing.Sim.Content.HearthfireLevels)
                    if (level.Level == s.HearthLevel + 1) st.hearthfire.nextUnitCap = level.UnitCap;
            st.hearthfire.pos = new Vector2(s.HearthX, s.HearthY);
            st.hearthfire.hp = s.HearthHp; st.hearthfire.maxHp = s.HearthMaxHp;
            var h = st.hero;
            h.pos = new Vector2(s.HeroX, s.HeroY);
            h.id = s.HeroId;   // his unit id, for MoveUnits, AttackTarget and AttackMove
            st.waveMultiplier = s.WaveMultiplier;
            h.hasMoveTo = s.HeroHasMoveTo; h.moveTo = new Vector2(s.HeroMoveToX, s.HeroMoveToY);
            // 19 Nov night (ui: "1 / 1" on his card): points, not a share; his max from content (sim State.Hero.MaxHp = content's hero hp).
            float heroMax = runner.Sim is RealSim heroSim && heroSim.Sim != null ? heroSim.Sim.Content.Hero.Hp : 0f;
            if (heroMax > 0f) { h.maxHp = heroMax; h.hp = s.HeroHp01 * heroMax; } else { h.hp = s.HeroHp01; h.maxHp = 1; }
            h.range = s.HeroRange;   // sim 1fe0c79: his reach with the weapon in hand (ui's ring)
            // A recall counting down (sim bd7170c), and "lost" when he cannot be shown: a position that is no number or off the map.
            h.recallIn = s.HeroRecallIn; h.healing = s.HeroHealing; h.focus = s.HeroFocus;
            h.lost = float.IsNaN(s.HeroX) || float.IsNaN(s.HeroY) || float.IsInfinity(s.HeroX) || float.IsInfinity(s.HeroY)
                || (runner.Sim != null && runner.Sim.Map.Width > 0 && (Mathf.Abs(s.HeroX) > runner.Sim.Map.Width / 2f + 1f || Mathf.Abs(s.HeroY) > runner.Sim.Map.Height / 2f + 1f));
            h.weapon = (UiWeapon)s.HeroWeapon;
            h.stackItem = s.HeroStackCount > 0 ? Name(names, s.HeroStackItem) : null;
            h.stackCount = s.HeroStackCount;
            h.stackMax = s.HeroStackMax;
            h.stackItem = s.HeroStackCountA > 0 ? Name(names, s.HeroStackItemA) : null; h.stackCount = s.HeroStackCountA;
            h.stackItem2 = s.HeroStackCountB > 0 ? Name(names, s.HeroStackItemB) : null; h.stackCount2 = s.HeroStackCountB;
            st.spawnRates.Clear();
            for (int i = 0; i < sim.EnemyNames.Count && i < s.SpawnRates.Length; i++) st.spawnRates[sim.EnemyNames[i]] = s.SpawnRates[i];
            st.endlessPerMinute = s.EndlessPerMinute;
            st.mapId = runner.MapName.StartsWith("maps/") ? runner.MapName.Substring(5) : runner.MapName;
            st.resumedOld = SaveSlot.ResumeDiffers;
            while (st.nextNight.Count > s.NightCount) st.nextNight.RemoveAt(st.nextNight.Count - 1);
            while (st.nextNight.Count < s.NightCount) st.nextNight.Add(new UiNightGroup());
            for (int i = 0; i < s.NightCount; i++)
            {
                var g = st.nextNight[i];
                int swarms = Math.Max(1, s.NightGroups[i]);
                g.enemy = s.NightKind[i]; g.swarms = swarms; g.count = s.NightTotal[i] / swarms; g.secondsApart = s.NightSecondsApart[i];
            }
            FillMinimap(s, sim);
            FillRange(s, sim);
            st.mapName = mapLabel ??= sim.Map.Name + BuildStamp() + (LastMapError != null ? " (" + LastMapError + ")" : "");
            h.dead = s.HeroState == RenderSnapshot.HeroDead;
            h.idle = RenderSnapshot.HeroIdleName(s.HeroIdle);   // why he stopped gathering, "" while he works (sim bd47290)
            h.respawnIn = s.HeroRespawnIn;
            h.leadingUnits = s.HeroLeading;
            st.hearthfire.level = s.HearthLevel;
            st.hearthfire.lit = s.HearthLit;
            st.hearthfire.light = (UiLight)s.HearthLight; st.hearthfire.lightReason = LightReasonName(s.HearthLightReason);

            // Buildings. Forks are gone (7 Nov): the junction is a building like any other.
            int total = s.BuildingCount;
            while (st.buildings.Count < total) st.buildings.Add(new UiBuilding());
            if (st.buildings.Count > total) st.buildings.RemoveRange(total, st.buildings.Count - total);
            for (int i = 0; i < s.BuildingCount; i++)
            {
                var b = st.buildings[i];
                b.id = s.BuildingId[i];
                b.kind = Name(sim.BuildingNames, s.BuildingKind[i]);
                b.pos = new Vector2(s.BuildingX[i], s.BuildingY[i]);
                b.reach = s.BuildingReach[i];   // sim 1fe0c79, ui 6546629
                b.rotation = s.BuildingRotation[i];
                b.maxHp = s.BuildingMaxHp[i] > 0 ? s.BuildingMaxHp[i] : 1f; b.hp = s.BuildingHp01[i] * b.maxHp;
                b.targetRule = RuleOf(s.BuildingRule[i]);
                // A tower with no shot left in any ammo line (design, 10 Nov: towers starving). Same rule as the
                // world's TowerDry hook: a wreck or a frame still rising is never dry.
                b.dry = s.BuildingShowsAmmo[i] && !s.BuildingWrecked[i] && !s.BuildingRising[i] && s.BuildingAmmoFraction[i] <= 0f;   // sim's AmmoFraction (639358a)
                b.hasRally = s.BuildingRallyX[i] != 0f || s.BuildingRallyY[i] != 0f;
                b.rally = new Vector2(s.BuildingRallyX[i], s.BuildingRallyY[i]);
                b.hasHopper = s.BuildingHopperMax[i] > 0;
                b.hopper.count = s.BuildingHopper[i];
                b.hopper.item = s.BuildingHopper[i] > 0 ? Name(names, s.BuildingHopperItem[i]) : null;
                b.fedPercent = s.BuildingFed[i];
                b.wrecked = s.BuildingWrecked[i];
                b.stall = RenderSnapshot.StallName(s.BuildingStall[i]);
                b.holdFire = s.BuildingHoldFire[i] == 1 ? "OnlyImmune" : s.BuildingHoldFire[i] == 2 ? "TooClose" : null;   // ui's words (11 Nov)
                b.idle = IdleName(s.BuildingIdle[i]);
                b.focus = s.BuildingFocus[i];
                b.paused = s.BuildingPaused[i];   // the card's Pause or Resume (sim bd7170c)
                b.light = (UiLight)s.BuildingLight[i]; b.lightReason = LightReasonName(s.BuildingLightReason[i]);
                b.pickedItem = Name(names, s.BuildingUnloaderItem[i]);
                b.lastAmmo = Name(names, s.BuildingLastShot[i]);
                int hn = s.HopperN[i], hb = i * RenderSnapshot.MaxHoppers;
                while (b.moreHoppers.Count < Math.Max(0, hn - 1)) b.moreHoppers.Add(new UiHopper());
                if (b.moreHoppers.Count > Math.Max(0, hn - 1)) b.moreHoppers.RemoveRange(Math.Max(0, hn - 1), b.moreHoppers.Count - Math.Max(0, hn - 1));
                for (int hi = 1; hi < hn; hi++)
                {
                    var mh = b.moreHoppers[hi - 1];
                    mh.item = Name(names, s.HopperItem[hb + hi]); mh.count = s.HopperCount[hb + hi]; mh.max = s.BuildingHopperMax[i] > 0 ? s.BuildingHopperMax[i] : 10;
                }
                if (hn > 0) { b.hasHopper = true; b.hopper.item = Name(names, s.HopperItem[hb]); b.hopper.count = s.HopperCount[hb]; }
                b.accepts.Clear();
                if (b.kind != null) AddFeeds(b.kind, b.accepts);
                b.arriving.Clear();
                if (arrived.TryGetValue(b.id, out var came))
                    foreach (var (item, at) in came) if (Time.time - at < ArrivingSeconds && !b.arriving.Contains(item)) b.arriving.Add(item);
                b.hopper.max = s.BuildingHopperMax[i];
                b.stone = s.BuildingStone[i];
                b.showsAmmo = ShowsAmmo(b.kind, s.BuildingShowsAmmo[i]);   // towers only (AmmoRule, 13 Nov: the kiln said "nothing to fire")
                b.ammo.Clear();
                for (int k = 0; k < s.BuildingAmmoCount[i]; k++)
                {
                    int at = i * RenderSnapshot.MaxAmmo + k;
                    b.ammo.Add(new UiAmmoLine { item = Name(sim.ItemNames, s.BuildingAmmoItem[at]), shots = s.BuildingAmmoShots[at], maxShots = s.BuildingAmmoMaxShots[at] });
                }
                // What the upgrade to stone would cost now: the kind's price, nothing once stone.
                b.upgradeCost.Clear();
                // 17 Nov (sim 2a5a84f5, ui c345db98): the tower's level, 1 wood, 2 stone, 3 iron; the next level's price, none at 3.
                b.level = Mathf.Max(1, s.BuildingLevel[i]);
                b.tier = s.BuildingTier[i]; b.tierMax = s.BuildingTierMax[i];
                b.chosenAmmo = Name(runner.Sim.ItemNames, s.BuildingChosenAmmo[i]);   // the Range's ammo picker (sim 33b4812a)   // 19 Nov (ui e773f118): the tower's tiers and what the next one gives
                b.nextRateScale = s.BuildingNextRateScale[i]; b.nextDamageScale = s.BuildingNextDamageScale[i]; b.nextHp = s.BuildingNextHp[i];
                if (s.BuildingLevel[i] >= 1) b.stone = b.level >= 2;
                // The belt blocks (sim 627ca758, ui eea03fd3).
                b.gateOpen = s.BuildingGateOpen[i];
                int fi = s.BuildingFilterItem[i];
                b.filterItem = fi >= 0 ? Name(sim.ItemNames, fi) : null;
                b.filterSide = fi >= 0 || (b.kind == "belt_filter") ? s.BuildingFilterSide[i] : -1;
                b.signalOn = s.BuildingSignalOn[i];
                b.outLinked = s.BuildingOutLinked[i];     // 18 Nov (sim 16425442, ui dd44877e): a gate or filter whose front leads nowhere
                b.watchesBelt = s.BuildingWatchesBelt[i]; // a watcher with no belt in front of it
                b.endBeside = s.BuildingEndBeside[i];      // sim 07c32a9d: an open belt end beside it runs along it, feeding nothing
                b.heroBoosted = s.BuildingHeroBoosted[i];   // ui d397b602, sim 7bdecaac: inside the hero's ring, firing faster
                if (b.heroBoosted && Catalog != null) Catalog.heroBoostPct = s.BuildingHeroBoost[i] * 100f;   // the level decides; the old stone flag must not make a fresh tower read as stone (22:42 build: iron offered first)
                if (b.kind != null && b.level < 3) AddUpgradeCost(b.kind, b.upgradeCost, b.level == 2);

                b.progress = s.BuildingProgress[i];
                Site(b.id, out b.rising, out b.buildProgress, out b.takeDownProgress);
            }

            // Rifts: open, seen and tonight's wave, live; every rift closed is the other way to win.
            int closed = 0;
            for (int r = 0; r < st.rifts.Count && r < s.RiftCount; r++)
            {
                var rift = st.rifts[r];
                rift.open = s.RiftOpen[r] && !s.RiftDormant[r]; rift.visible = s.RiftVisible[r];   // ui 3c899471: a sleeping rift draws dim on the minimap
                rift.side = r < s.RiftSide.Length ? s.RiftSide[r] : -1;   // sim e56ecf30: the side it attacks (0 n, 1 e, 2 s, 3 w, -1 unknown)
                rift.nextWave.Clear();
                foreach (var (enemy, count) in s.RiftWave[r]) rift.nextWave.Add(new UiWaveEntry { enemyKind = Name(sim.EnemyNames, enemy), count = count });
                if (!rift.open) closed++;
            }
            st.allRiftsClosed = s.RiftCount > 0 && closed == s.RiftCount;
            // The rifts that attack tonight (ui's ids, index plus 1): the sim's chosen one when it says, else every open
            // rift with a wave written for tonight (two on a boss night). The world's rift glow reads the same rule.
            st.wakingRifts.Clear();
            for (int r = 0; r < st.rifts.Count && r < s.RiftCount; r++)
                if (s.RiftChosen >= 0 ? r == s.RiftChosen : s.RiftOpen[r] && s.RiftWave[r].Count > 0) st.wakingRifts.Add(r + 1);
            // Outposts: the buildings of that kind, with how far they see.
            st.outposts.Clear();
            for (int i = 0; i < s.BuildingCount; i++)
                if (Name(sim.BuildingNames, s.BuildingKind[i]) == "outpost" && !s.BuildingWrecked[i])
                    st.outposts.Add(new UiOutpost { id = s.BuildingId[i], pos = new Vector2(s.BuildingX[i], s.BuildingY[i]), radius = s.OutpostSees });
            FillBuildCircles(s);

            while (st.belts.Count < s.BeltCount) st.belts.Add(new UiBelt());
            if (st.belts.Count > s.BeltCount) st.belts.RemoveRange(s.BeltCount, st.belts.Count - s.BeltCount);
            for (int i = 0; i < s.BeltCount; i++)
            {
                st.belts[i].id = s.BeltId[i];   // the sim's id: Take down sends Remove with it
                st.belts[i].from = new Vector2(s.BeltFromX[i], s.BeltFromY[i]);
                st.belts[i].to = new Vector2(s.BeltToX[i], s.BeltToY[i]);
                st.belts[i].deadEnd = s.BeltDeadEnd[i]; st.belts[i].endRefused = s.BeltEndRefused[i];   // sim d0aa6af: its end touches a building that does not take what comes (ui 8af25f0)
                st.belts[i].bridge = s.BeltBridge[i];
                Site(st.belts[i].id, out st.belts[i].rising, out st.belts[i].buildProgress, out st.belts[i].takeDownProgress);
            }

            // Only what the fog shows reaches the UI, so no health bar, alarm or name can appear over a
            // body the world does not draw (the same fog bytes the world renderers test).
            int n = 0;
            var e = s.Enemies;
            for (int i = 0; i < e.High && n < st.enemies.Length; i++)
            {
                if (!e.Alive[i] || !s.Visible(e.X[i], e.Y[i])) continue;
                st.enemies[n].id = (e.Generation[i] << 20) | (1 << 16) | i;   // the sim's id layout: generation, kind 1 (enemy), slot
                st.enemies[n].kind = Name(sim.EnemyNames, e.Kind[i]);
                st.enemies[n].pos = new Vector2(e.X[i], e.Y[i]);
                st.enemies[n].range = e.Range[i];
                st.enemies[n].maxHp = e.MaxHp[i] > 0 ? e.MaxHp[i] : 1f;
                st.enemies[n].hp = e.Hp01[i] * st.enemies[n].maxHp;
                n++;
            }
            st.enemyCount = n;

            // The necromancer holding the night (sim b789bea): set while he lives, fog or not, so the bar can lead the
            // player to him; nightHeld once the night's time is up and dawn waits on him. His next summons from sim f7ec370.
            st.nightHeld = s.NightHeld;
            int hs = s.HolderSlot;
            if (hs >= 0 && hs < e.High && e.Alive[hs])
            {
                var ho = st.holder ?? (holderKept ??= new UiNightHolder());
                ho.enemyId = (e.Generation[hs] << 20) | (1 << 16) | hs;
                ho.kind = Name(sim.EnemyNames, e.Kind[hs]);
                ho.pos = new Vector2(e.X[hs], e.Y[hs]);
                ho.maxHp = e.MaxHp[hs] > 0 ? e.MaxHp[hs] : 1f;
                ho.hp = e.Hp01[hs] * ho.maxHp;
                ho.nextSummonIn = s.HolderSummonIn; ho.nextSummonKind = s.HolderSummonIn >= 0f ? Name(sim.EnemyNames, s.HolderSummonKind) : null;   // -1 and null once his list is done
                st.holder = ho;
            }
            else st.holder = null;

            // Walls: health, how they mend (content walls.<kind>.repairItem and repairPerItem), and
            // whether they can fall at all.
            var wallNames = sim.WallNames;
            while (st.walls.Count < s.WallCount) st.walls.Add(new UiWall());
            if (st.walls.Count > s.WallCount) st.walls.RemoveRange(s.WallCount, st.walls.Count - s.WallCount);
            for (int i = 0; i < s.WallCount; i++)
            {
                var w = st.walls[i];
                w.id = s.WallId[i];
                w.from = new Vector2(s.WallFromX[i], s.WallFromY[i]); w.to = new Vector2(s.WallToX[i], s.WallToY[i]);
                w.kind = Name(wallNames, s.WallKind[i]);
                Site(w.id, out w.rising, out w.buildProgress, out w.takeDownProgress);
                w.maxHp = s.WallMaxHp[i]; w.hp = s.WallHp01[i] * s.WallMaxHp[i];
                WallStep(s.WallKind[i], out w.level, out w.maxLevel);   // ui da9b9778: "Level 2 of 4"
                if (w.kind != null) FillRepair(w);
            }
            st.stats.Clear(); foreach (var kv in s.Stats) st.stats[kv.Key] = kv.Value;

            while (st.beltGaps.Count < s.GapCount) st.beltGaps.Add(new UiBelt());
            if (st.beltGaps.Count > s.GapCount) st.beltGaps.RemoveRange(s.GapCount, st.beltGaps.Count - s.GapCount);
            for (int i = 0; i < s.GapCount; i++) { st.beltGaps[i].from = new Vector2(s.GapFromX[i], s.GapFromY[i]); st.beltGaps[i].to = new Vector2(s.GapToX[i], s.GapToY[i]); }
            n = 0;
            var u = s.Units;
            for (int i = 0; i < u.High && n < st.units.Length; i++)
            {
                if (!u.Alive[i]) continue;
                st.units[n].id = (u.Generation[i] << 20) | (3 << 16) | i;   // kind 3 (unit)
                st.units[n].kind = Name(sim.UnitNames, u.Kind[i]);
                st.units[n].pos = new Vector2(u.X[i], u.Y[i]);
                st.units[n].range = u.Range[i];
                st.units[n].maxHp = u.MaxHp[i] > 0 ? u.MaxHp[i] : 1f;
                st.units[n].hp = u.Hp01[i] * st.units[n].maxHp;
                st.units[n].idle = IdleName(u.Idle[i]);
                st.units[n].targetRule = RuleOf(u.Rule[i]);
                st.units[n].focus = u.Focus[i];
                st.units[n].homeId = u.Home[i];   // the barracks that made it, 0 when none
                n++;
            }
            st.unitCount = n;
            // The ember tree: embers to spend and what is bought, as the sim last copied them.
            st.embers = s.Embers;
            if (st.researched.Count != s.Researched.Count) { st.researched.Clear(); st.researched.AddRange(s.Researched); }
        }

        // "First light, build Nov 4 00:31": the map name with the build's date, read once per run.
        string mapLabel;
        static string BuildStamp()
        {
            var t = Resources.Load<TextAsset>("Content/build-stamp");
            return t != null ? ", build " + t.text.Trim() : "";
        }

        // The minimap's grid: the sim's fog grid, its fog bytes (0 dark, 1 seen) when the fog changes,
        // and the ground on the same grid (0 ground, 1 water, 2 frozen water, 3 rock, 4 forest, 5 plateau,
        // 6 ramp) once per run and again when the lakes freeze or thaw. Water, rock and forest come from
        // the sim's blocking grid, plateaus and ramps from the map's polygons.
        const float MinimapRampReach = 4f;   // world units from a ramp's edge that the minimap paints as ramp
        int minimapFog = -1, minimapRun = -1;
        bool minimapFrozen;
        int minimapFogRun = -1;
        void FillMinimap(RenderSnapshot s, ISimSource sim)
        {
            var m = State.map;
            if (s.FogWidth == 0) return;
            int w = s.FogWidth, h = s.FogHeight, n = w * h;
            m.cellSize = s.FogCell; m.width = w; m.height = h;
            m.bounds = new Rect(s.FogOriginX, s.FogOriginY, w * s.FogCell, h * s.FogCell);
            if (m.fog == null || m.fog.Length != n) { m.fog = new byte[n]; m.explored = new byte[n]; minimapFog = -1; }
            // A new run restarts the sim's fog count, so the same number can come back with other cells: copy again then
            // (11 Nov, so the minimap never keeps the last run's fog on a map of the same size).
            if (minimapFogRun != runner.RunNumber) { minimapFogRun = runner.RunNumber; minimapFog = -1; }
            if (s.FogVersion != minimapFog)
            {
                // fog: in sight now (1) or not (0); explored: seen at least once (1) or never (0).
                minimapFog = s.FogVersion;
                for (int i = 0; i < n && i < s.Fog.Length; i++) { m.fog[i] = s.Fog[i] >= 2 ? (byte)1 : (byte)0; m.explored[i] = s.Fog[i] > 0 ? (byte)1 : (byte)0; }
            }
            if (m.terrain != null && m.terrain.Length == n && minimapRun == runner.RunNumber && minimapFrozen == s.LakesFrozen) return;
            minimapRun = runner.RunNumber; minimapFrozen = s.LakesFrozen;
            if (m.terrain == null || m.terrain.Length != n) m.terrain = new byte[n];
            var map = sim.Map;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    float px = s.FogOriginX + (x + 0.5f) * s.FogCell, py = s.FogOriginY + (y + 0.5f) * s.FogCell;
                    byte t = 0;
                    byte g = map.TerrainAt(px, py);
                    if (g == 3 || g == 4) t = g;
                    if (t == 0)
                        foreach (var (poly, ramps) in map.Plateaus)
                        {
                            if (MapView.Inside(poly, px, py)) { t = 5; break; }
                            foreach (var (ax, ay, bx, by) in ramps)
                                if (SegmentDistance(px, py, ax, ay, bx, by) < MinimapRampReach) { t = 6; break; }
                            if (t != 0) break;
                        }
                    if (t == 0 && g == 1) t = 1;
                    if (t == 0 && g == 2) t = s.LakesFrozen ? (byte)2 : (byte)1;
                    m.terrain[y * w + x] = t;
                }
            m.terrainVersion++;
        }

        static float SegmentDistance(float px, float py, float ax, float ay, float bx, float by)
        {
            float dx = bx - ax, dy = by - ay, l2 = dx * dx + dy * dy;
            float t = l2 > 0 ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / l2) : 0f;
            float qx = ax + dx * t - px, qy = ay + dy * t - py;
            return Mathf.Sqrt(qx * qx + qy * qy);
        }

        const float ArrivingSeconds = 5f;
        readonly Dictionary<int, List<(string, float)>> arrived = new Dictionary<int, List<(string, float)>>();

        // The sim's own tables, ring patches applied; null on a sim with none.
        Hollowtide.Core.Tables SimTables => runner.Sim is RealSim real ? real.Sim.Content.Tables : null;

        // The items a kind of tower eats.
        void AddFeeds(string kind, List<string> into)
        {
            var tables = SimTables;
            int k = tables != null ? tables.FindBuilding(kind) : -1;
            if (k < 0 || tables.Buildings[k].FeedByItem == null) return;
            var feeds = tables.Buildings[k].FeedByItem;
            for (int item = 0; item < feeds.Length; item++) if (feeds[item] != null) into.Add(tables.Items[item]);
        }

        // A kind's price to upgrade to stone.
        void AddUpgradeCost(string kind, Dictionary<string, int> into, bool toIron = false)
        {
            var tables = SimTables;
            int k = tables != null ? tables.FindBuilding(kind) : -1;
            var cost = k >= 0 ? (toIron ? tables.Buildings[k].IronUpgradeCost : tables.Buildings[k].UpgradeCost) : null;
            if (cost == null) return;
            foreach (int item in cost.Items) into[tables.Items[item]] = cost.Count(item);
        }

        // How a wall kind mends.
        // A wall kind's step on its upgradeTo chain (sim rules 40 and 41: wooden 1, plank 2, stone 3, ironbound 4; the gates the same):
        // 1 plus the kinds that step up to it, and the chain's length. 0 and 0 when the tables are not there.
        int[] wallLevel, wallMaxLevel;
        void WallStep(int kind, out int level, out int maxLevel)
        {
            level = maxLevel = 0;
            if (wallLevel == null)
            {
                if (!(runner.Sim is RealSim rs)) return;
                var walls = rs.Sim.Content.Tables.Walls;
                wallLevel = new int[walls.Count]; wallMaxLevel = new int[walls.Count];
                for (int k = 0; k < walls.Count; k++)
                {
                    int back = 0, cur = k;
                    for (int guard = 0; guard < 16; guard++) { int prev = -1; for (int j = 0; j < walls.Count; j++) if (walls[j].UpgradeTo == cur) { prev = j; break; } if (prev < 0) break; back++; cur = prev; }
                    int ahead = 0; cur = k;
                    for (int guard = 0; guard < 16 && walls[cur].UpgradeTo >= 0; guard++) { cur = walls[cur].UpgradeTo; ahead++; }
                    wallLevel[k] = back + 1; wallMaxLevel[k] = back + 1 + ahead;
                }
            }
            if (kind >= 0 && kind < wallLevel.Length) { level = wallLevel[kind]; maxLevel = wallMaxLevel[kind]; }
        }

        void FillRepair(UiWall wall)
        {
            var tables = SimTables;
            int k = tables != null ? tables.FindWall(wall.kind) : -1;
            if (k < 0 || tables.Walls[k].RepairItem < 0) return;
            wall.repairItem = tables.Items[tables.Walls[k].RepairItem];
            wall.hpPerItem = tables.Walls[k].RepairPerItem;
        }

        // The sim's target rule (0 closest to the goal, 1 strongest, 2 weakest) in the UI's words.
        static UiTargetRule RuleOf(byte r) => r == 1 ? UiTargetRule.Strongest : r == 2 ? UiTargetRule.Weakest : r == 3 ? UiTargetRule.FlyersFirst : r == 4 ? UiTargetRule.Nearest : UiTargetRule.ClosestToHearthfire;

        // The Range (19 Nov, sim 80d85382, ui 34d2e258): the map's flags, its lanes (once per map) and the counters every tick.
        MapView rangeLanesOf;
        void FillRange(RenderSnapshot s, ISimSource sim)
        {
            var st = State; var map = sim.Map;
            st.rangeMap = map.TowerCounters; st.dayOnly = map.DayOnly; st.endlessAmmo = map.EndlessAmmo;
            if (rangeLanesOf != map)
            {
                rangeLanesOf = map; st.lanes.Clear();
                foreach (var l in map.Lanes) st.lanes.Add(new UiLane { id = l.id, kind = Name(sim.EnemyNames, l.kind), from = new Vector2(l.fromX, l.fromY), to = new Vector2(l.toX, l.toY), width = l.width });
            }
            // His 17:26 Range run: the counts lists changed while read (the sim thread fills them); read by index, a missing one skipped.
            st.towerCounts.Clear();
            var tc = s.TowerCounts; for (int i = 0; i < tc.Count; i++) { Hollowtide.Game.TowerCount c; try { c = tc[i]; } catch (System.ArgumentOutOfRangeException) { break; } if (c == null) continue; st.towerCounts.Add(new UiTowerCount { tower = c.Tower, kind = c.EnemyKind < 0 ? null : Name(sim.EnemyNames, c.EnemyKind), damage = c.Damage, damage20 = c.Damage20, kills = c.Kills, kills20 = c.Kills20, shots = c.Shots, shots20 = c.Shots20 }); }
            st.laneCounts.Clear();
            var lc = s.LaneCounts; for (int i = 0; i < lc.Count; i++) { Hollowtide.Game.LaneCount c; try { c = lc[i]; } catch (System.ArgumentOutOfRangeException) { break; } if (c == null) continue; st.laneCounts.Add(new UiLaneCount { lane = c.Lane, id = c.Id, damage = c.Damage, damage20 = c.Damage20, kills = c.Kills, kills20 = c.Kills20, left = c.Left }); }
        }
        // ui's lane tag click and Shift+1 to 9: the camera over lane i, its middle (world's CameraRig through MainBoot).
        public static System.Action<Vector2> LookAt;
        public void FocusLane(int i)
        {
            var st = State;
            if (i < 0 || i >= st.lanes.Count) return;
            var l = st.lanes[i];
            LookAt?.Invoke((l.from + l.to) * 0.5f);
        }

        static string Name(IReadOnlyList<string> list, int i) => i >= 0 && i < list.Count ? list[i] : null;

        // The sim's light reason in words for the UI ("BackingUp"), null for None (a green light). The
        // names are made once, so a frame allocates nothing.
        static string[] reasonNames;
        static string LightReasonName(byte reason)
        {
            if (reasonNames == null)
            {
                var values = (Hollowtide.Core.LightReason[])Enum.GetValues(typeof(Hollowtide.Core.LightReason));
                int top = 0;
                foreach (var v in values) top = Math.Max(top, (int)v);
                reasonNames = new string[top + 1];
                foreach (var v in values) reasonNames[(int)v] = v == Hollowtide.Core.LightReason.None ? null : v.ToString();
            }
            return reason < reasonNames.Length ? reasonNames[reason] : null;
        }

        // The bar's catalog: shift-ui's names and colours, with costs read from content/buildings.json.
        // The building card's facts, from content: recipes (what goes in, what comes out, or a unit),
        // what a tower eats in its own order (not the plain "arrow", which is a belt item only),
        // shots per item where an item gives several, and "takes anything" for the store and the fire.
        static void CardFields(BarRow row, JToken spec)
        {
            row.recipes.Clear();
            if (spec["recipes"] is JArray recipes)
                foreach (var rc in recipes)
                {
                    var r = new UiRecipe { unit = (string)rc["unit"] };
                    if (rc["in"] is JObject i) foreach (var q in i.Properties()) r.input[q.Name] = (int)q.Value;
                    if (rc["out"] is JObject o) foreach (var q in o.Properties()) r.output[q.Name] = (int)q.Value;
                    row.recipes.Add(r);
                }
            row.eats.Clear(); row.shotsPerItem.Clear();
            row.damage ??= new Dictionary<string, float>();
            row.damage.Clear();
            var order = spec["feedPriority"] as JArray;
            if (order != null) foreach (var x in order) { var it = (string)x; if (it != "arrow" && !row.eats.Contains(it)) row.eats.Add(it); }
            if (spec["feeds"] is JObject feeds)
                foreach (var f in feeds.Properties())
                {
                    if (f.Name != "arrow" && !row.eats.Contains(f.Name)) row.eats.Add(f.Name);
                    if (f.Value["shotsPerItem"] != null) row.shotsPerItem[f.Name] = (int)f.Value["shotsPerItem"];
                    // The building card's damage a shot, per ammo item (content's "damage" on the feed).
                    if (f.Value["damage"] != null) row.damage[f.Name] = (float)f.Value["damage"];
                }
            row.takesAnything = row.kind == "storehouse" || row.kind == "hearthfire";
            row.upgradeCost.Clear();
            if (spec["stoneUpgradeCost"] is JObject uc) foreach (var q in uc.Properties()) row.upgradeCost[q.Name] = (int)q.Value;
            // Words for a feed, if content has them ("note" on a feed).
            if (spec["feeds"] is JObject fn) foreach (var f in fn.Properties()) if (f.Value["note"] != null) row.feedNote[f.Name] = (string)f.Value["note"];
            // What an extractor row makes, from the nodes it stands on (lumber_camp, mine).
            if ((spec["nodeKinds"] ?? spec["nodes"]) is JArray nodeKinds && row.makes.Count == 0)
                foreach (var x in nodeKinds) { var item = NodeItem((string)x); if (item != null && !row.makes.Contains(item)) row.makes.Add(item); }
            // Rings for the ghost: a tower's reach and dead zone, and how far a building sees (the outpost).
            // A lumber camp or mine works the nodes inside this circle (shown on hover and in the ghost).
        }

        // A node kind's item: woods give wood, quarry stone, the others their own name's ore.
        static string NodeItem(string node) => node == "woods" ? "wood" : node == "quarry" ? "stone" : node == "iron" ? "iron_ore" : node;

        /// <summary>15 Nov: items content marks "retired" (plank): kept by the sim so old saves load, never shown in the pile.</summary>
        public static readonly HashSet<string> RetiredItems = new HashSet<string>();

        static bool Retired(JToken spec) => spec is JObject o && (bool?)o["retired"] == true;

        public static UiCatalog MakeCatalog(IReadOnlyDictionary<string, string> content, int maxRing = int.MaxValue)
        {
            // The UI cannot see the sim: give it the sim's tile size before any row is sized in tiles.
            PlacementTool.Tile = Hollowtide.Game.GameContent.TileSize;
            var c = HollowtideCatalog.Create();
            c.maxRing = maxRing;
            // Rings for the admin panel: every item, enemy and unit kind, from content (missing means 0).
            foreach (var file in new[] { "items", "enemies", "units" })
                if (content.TryGetValue(file, out var ft))
                    foreach (var p in JObject.Parse(ft).Properties())
                        c.rings[p.Name] = p.Value is JObject o && o["ring"] != null ? (int)o["ring"] : 0;
            RetiredItems.Clear();
            if (content.TryGetValue("items", out var itemsText))
                foreach (var p in JObject.Parse(itemsText).Properties()) if (Retired(p.Value)) RetiredItems.Add(p.Name);
            if (content.TryGetValue("enemies", out var et))
            {
                c.enemyOrder.Clear();
                c.bosses.Clear();
                foreach (var p in JObject.Parse(et).Properties())
                {
                    c.enemyOrder.Add(p.Name);
                    if (p.Value is JObject eo && (bool?)eo["boss"] == true) c.bosses.Add(p.Name);
                }
                // 18 Nov (ui abcc1990): the book's monster pages. Numbers from enemies.json; flies, boss and the best tower from counters.json;
                // what and special from content's own sentences (the fields "what" and "special" on the enemy row, empty until content writes them).
                c.liveEffects = new HashSet<string>(Hollowtide.Game.TechEffects.Live);   // ui c8360c68, sim 85e87e2b: the tech effects the sim applies today
                if (content.TryGetValue("words", out var wt)) try { c.heroAuraWords = (string)JObject.Parse(wt)["heroAura"]?["what"]; } catch (Exception) { }   // ui 53384837
                c.bookEnemies.Clear();
                JObject counters = null;
                if (content.TryGetValue("counters", out var ct)) try { counters = JObject.Parse(ct)["enemies"] as JObject; } catch (Exception) { counters = null; }
                foreach (var p in JObject.Parse(et).Properties())
                {
                    if (!(p.Value is JObject eo)) continue;
                    var co = counters?[p.Name] as JObject;
                    c.bookEnemies[p.Name] = new UiBookEnemy
                    {
                        kind = p.Name, name = (string)eo["displayName"] ?? p.Name,
                        hp = (float?)eo["hp"] ?? 0f, speed = (float?)eo["speed"] ?? 0f, damage = (float?)eo["damage"] ?? 0f, attacksPerSecond = (float?)eo["attacksPerSecond"] ?? 0f,
                        flies = (bool?)co?["flies"] ?? (bool?)eo["flies"] ?? false, boss = (bool?)co?["boss"] ?? (bool?)eo["boss"] ?? false,
                        beatenBy = (string)co?["bestTower"]?["label"],
                        what = (string)eo["what"], special = (string)eo["special"],
                    };
                }
            }
            if (content.TryGetValue("units", out var ut)) { c.unitKinds.Clear(); foreach (var p in JObject.Parse(ut).Properties()) c.unitKinds.Add(p.Name); }
            // Every map in content/maps (generated gen-<seed> maps included), named by the map's "name".
            var maps = new List<(string, string)>();
            foreach (var kv in content)
            {
                if (!kv.Key.StartsWith("maps/")) continue;
                string id = kv.Key.Substring(5), label = id;
                try { label = (string)JObject.Parse(kv.Value)["name"] ?? id; } catch { }
                maps.Add((id, label));
            }
            maps.Sort((a, b) => a.Item1 == GameMaps.Id(GameMaps.Tutorial) ? -1 : b.Item1 == GameMaps.Id(GameMaps.Tutorial) ? 1 : string.CompareOrdinal(a.Item1, b.Item1));
            if (maps.Count > 0) { c.maps.Clear(); c.maps.AddRange(maps); }
            if (!content.TryGetValue("buildings", out var text)) return c;
            var b = JObject.Parse(text);
            // 17 Nov (ui 4cf251d, Yassine: "No handwritten plz"): the bar comes from content alone: content/bar.json's groups, and one
            // entry per building and wall kind not retired, each in its own "group". A retired kind gets no button; an old save's piece
            // keeps its name.
            {
                var groups = new List<Hollowtide.UI.BarGroup>();
                if (content.TryGetValue("bar", out var barText) && JObject.Parse(barText)["groups"] is JArray ga)
                    foreach (var g in ga) groups.Add(new Hollowtide.UI.BarGroup { id = (string)g["id"], label = (string)g["label"], icon = (string)g["icon"], bestFirst = (bool?)g["bestFirst"] ?? false });
                var entries = new List<Hollowtide.UI.BarEntry>();
                void Entry(string name, JObject o, bool wall)
                {
                    if (Retired(o)) return;
                    float cost = 0f; if (o["cost"] is JObject co) foreach (var q in co.Properties()) cost += (float)q.Value;
                    entries.Add(new Hollowtide.UI.BarEntry
                    {
                        name = name, label = (string)o["displayName"], hint = (string)o["what"], group = (string)o["group"], contentKind = (string)o["kind"], shape = (string)o["shape"],
                        level = (int?)o["level"] ?? 1, ring = (int?)o["ring"] ?? 0, order = (float?)o["barOrder"] ?? float.NaN, costSum = cost,
                        wall = wall, gate = wall && o["width"] != null, key = (string)o["key"],
                    });
                }
                foreach (var p in b.Properties()) if (p.Name != "walls" && p.Value is JObject o) Entry(p.Name, o, false);
                if (b["walls"] is JObject wl) foreach (var p in wl.Properties()) if (p.Value is JObject o) Entry(p.Name, o, true);
                if (groups.Count == 0) UnityEngine.Debug.LogWarning("bar: content has no bar.json groups; every button shows under \"?\"");
                c.LoadBar(entries, groups);
            }
            foreach (var row in c.rows)
            {
                JToken spec = b[row.kind];
                if (spec == null && b["walls"] != null) spec = b["walls"][row.kind];
                if (spec == null) continue;
                // The belt's price: costPerTile, or the older keys, so both old and new content load.
                var perLength = spec["costPerTile"] ?? spec["costPerMetre"];
                var cost = spec["costPerTile"] ?? spec["cost"] ?? spec["costPerMetre"];
                if (cost is JObject co)
                {
                    row.cost.Clear();
                    foreach (var p in co.Properties()) row.cost[p.Name] = (int)p.Value;
                    row.costIsPerMetre = spec["costPerTile"] != null || (spec["costPerMetre"] != null && spec["cost"] == null);
                }
                { var tiles = spec["tiles"] != null ? (float)spec["tiles"] : row.kind == "hearthfire" ? 2f : 1f; row.size = tiles * Hollowtide.Game.GameContent.TileSize; }
                // A wall kind's width in tile edges (the gate: 3), so its ghost is as long as content says.
                if (spec["width"] != null) row.gateTiles = (int)spec["width"];
                // Price per metre with its decimals (belt wood 0.5); the UI rounds up like the sim.
                if (perLength is JObject pm) { row.perMetre.Clear(); foreach (var p in pm.Properties()) row.perMetre[p.Name] = (float)p.Value; }
                // The ring the row belongs to; walls carry it per kind, the rest at the top level.
                if (spec["ring"] != null) row.ring = (int)spec["ring"];
                if (spec["level"] != null) row.level = (int)spec["level"];
                else if (b["walls"]?["ring"] != null) row.ring = (int)b["walls"]["ring"];
                // Plain words from content: the button's name and its one-line "what it does".
                if (spec["displayName"] != null) row.label = (string)spec["displayName"];
                if (spec["what"] != null) row.hint = (string)spec["what"];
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
                if (expanded.Contains(row.kind) || !(b[row.kind]?["barEntries"] is JArray entries) || entries.Count == 0) continue;
                expanded.Add(row.kind);
                var copies = new List<BarRow>();
                foreach (var e in entries)
                {
                    var r = row.Copy();
                    // What this entry makes: its own "makes" list if content has one, else the items
                    // of the nodes it stands on (woods: wood; the rock nodes: their ore).
                    r.makes = new List<string>();
                    if (e["makes"] is JArray mk) foreach (var x in mk) r.makes.Add((string)x);
                    else if (e["nodes"] is JArray nodes) foreach (var x in nodes) { var item = NodeItem((string)x); if (item != null && !r.makes.Contains(item)) r.makes.Add(item); }
                    if (e["displayName"] != null) r.label = (string)e["displayName"];
                    if (e["what"] != null) r.hint = (string)e["what"];
                    copies.Add(r);
                }
                string kind = row.kind;
                c.rows.RemoveAll(x => x.kind == kind);
                c.rows.InsertRange(Math.Min(i, c.rows.Count), copies);
                i += copies.Count - 1;
            }
            // The ember tree's technologies, from content/tech.json when it is there (the UI's twelve defaults otherwise).
            // Content writes the columns in lower case ("towers"); the UI's columns are "Towers", "Hero" and "Works".
            if (content.TryGetValue("tech", out var techText) && JObject.Parse(techText)["techs"] is JArray techs)
            {
                c.techs.Clear();
                foreach (var t in techs)
                {
                    string col = (string)t["column"] ?? "";
                    c.techs.Add(new TechRow
                    {
                        id = (string)t["id"], column = col.Length > 0 ? char.ToUpperInvariant(col[0]) + col.Substring(1) : col,
                        tier = (int?)t["tier"] ?? 1, name = (string)t["name"] ?? (string)t["id"], line = (string)t["line"] ?? "",
                        effect = (string)t["effect"] ?? "", amount = (float?)t["amount"] ?? 0f,
                        // 18 Nov, the ember tree (ui d15320f1): its branch, fork, side and family, its price in embers, what it needs first.
                        branch = (string)t["branch"], fork = (string)t["fork"], side = (string)t["side"], family = (string)t["family"],
                        cost = (int?)t["cost"] ?? 1, requiresSideOf = (string)t["requiresSideOf"],   // ui 428a8ecb: a fork id
                        requires = ReqList(t["requires"]),
                    });
                }
            }
            return c;
        }
    }
}
