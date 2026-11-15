using System.Collections.Generic;
using UnityEngine;

namespace Hollowtide.UI
{
    // BeltGesture's questions answered by the running game (IUiGame): the drawn belt the player's mouse makes goes through
    // the same BeltGesture code that sim's HisBuilds suite replays (14 Nov, design: "the code the suite runs must be the
    // code his mouse runs"). Only the mapping lives here; no belt rules.
    public sealed class GameBeltAnswers : IBeltAnswers
    {
        readonly IUiGame game;
        readonly UiCatalog catalog;
        readonly string kind;
        readonly float tile;

        public GameBeltAnswers(IUiGame game, UiCatalog catalog, string beltKind, float tile) { this.game = game; this.catalog = catalog; kind = beltKind; this.tile = tile; }

        static Vector2 V((float x, float y) p) => new Vector2(p.x, p.y);
        static (float x, float y) T(Vector2 v) => (v.x, v.y);
        static void Copy(List<Vector2> from, List<(float x, float y)> into) { into.Clear(); foreach (var v in from) into.Add(T(v)); }
        readonly List<Vector2> leg = new List<Vector2>();

        public BeltCheck Check(List<(float x, float y)> points, int pressedOn, int releasedOn)
        {
            var cmd = new PlaceBelt { kind = kind, pressedOn = pressedOn, releasedOn = releasedOn };
            foreach (var p in points) cmd.points.Add(V(p));
            bool known = CheckMemo.TryCheck(game, cmd, out var r);   // the last answer while the game has none (15 Nov)
            var c = new BeltCheck { known = known, ok = !known || r.ok, reason = known ? r.reason : null };
            if (!known) return c;
            if (r.lineTiles != null) foreach (var t in r.lineTiles) c.tiles.Add((T(t.pos), t.status));
            if ((r.refusedAt ?? r.crossAt) is Vector2 one) c.at = T(one);
            if (r.points != null) { c.laid = new List<(float x, float y)>(); foreach (var v in r.points) c.laid.Add(T(v)); }
            return c;
        }

        // A named port, or -1 for any free one (14 Nov, case 5: the entry follows the pointer).
        public bool RouteIn((float x, float y) from, int building, int port, List<(float x, float y)> into, out string why)
        {
            bool ok = game.TryRouteInPort(V(from), building, port, leg, out why); Copy(leg, into); return ok;
        }
        public bool RouteOut(int building, (float x, float y) to, int port, List<(float x, float y)> into, out string why)
        {
            bool ok = game.TryRouteOutPort(building, V(to), port, leg, out why); Copy(leg, into); return ok;
        }
        public bool RouteBelt(int fromBuilding, int toBuilding, int outPort, int inPort, List<(float x, float y)> into, out string why)
        {
            bool ok = game.TryRouteBeltPorts(fromBuilding, toBuilding, outPort, inPort, leg, out why); Copy(leg, into); return ok;
        }
        public bool RoutePoints((float x, float y) a, (float x, float y) b, List<(float x, float y)> into, out string why)
        {
            bool ok = game.TryRoutePoints(V(a), V(b), leg, out why); Copy(leg, into); return ok;
        }

        readonly List<UiPort> ports = new List<UiPort>();
        List<BeltPort> Ports(int building, bool inputs)
        {
            var list = new List<BeltPort>();
            if (!game.TryPorts(building, inputs, ports)) return list;
            foreach (var p in ports) list.Add(new BeltPort { tile = T(p.tile), side = p.side, taken = p.taken });
            return list;
        }
        public List<BeltPort> Inputs(int building) => Ports(building, true);
        public List<BeltPort> Outputs(int building) => Ports(building, false);

        public int BuildingAt((float x, float y) at)
        {
            var hit = Picked.At(game.State, V(at), catalog, false);
            return hit.kind == Picked.Kind.Building || hit.kind == Picked.Kind.Hearthfire ? hit.id : 0;
        }

        public bool BeltOn((float x, float y) at)
        {
            var q = V(at);
            foreach (var b in game.State.belts) if (PlacementTool.OnTile(b, q)) return true;
            return false;
        }

        // Anything built or blocking within metres: a building, tower or router, the Hearthfire, a belt, a wall, a tree or a
        // rock. Cliffs and water are not in the UI's state yet: resting on the tile makes the turn precise there.
        public bool Near((float x, float y) at, float metres)
        {
            var s = game.State; var q = V(at);
            foreach (var b in s.buildings)
            {
                var row = catalog.Row(b.kind);
                float half = (row != null ? row.size : tile) / 2f;
                if (Mathf.Abs(q.x - b.pos.x) <= half + metres && Mathf.Abs(q.y - b.pos.y) <= half + metres) return true;
            }
            if ((s.hearthfire.pos - q).magnitude <= 2.2f + metres) return true;
            foreach (var b in s.belts) { var m = (b.from + b.to) / 2f; if (Mathf.Abs(m.x - q.x) <= metres && Mathf.Abs(m.y - q.y) <= metres) return true; }
            foreach (var w in s.walls) if (Picked.DistToSegment(q, w.from, w.to) <= metres) return true;
            foreach (var n in s.nodes) if ((n.pos - q).magnitude <= n.radius + metres) return true;
            return false;
        }
    }
}
