using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    public sealed class Ruin
    {
        public int Id;
        public string Name;
        public Vec2 Pos;
        public bool Looted;
        /// <summary>Shown to the player: always, since FTT-365 retired the fog.</summary>
        public bool Known = true;
        public Dictionary<string, int> Reward;
    }

    public sealed partial class Sim
    {
        /// <summary>"ends 1.4 m from kiln (id 12), nearest input socket north at (-26, 11)": helps a map author move a belt end onto a socket.</summary>
        string NearestSocketNote(Vec2 p, bool input, string verb)
        {
            int best = -1;
            float bestD = float.MaxValue;
            for (int s = 0; s < World.Buildings.High; s++)
            {
                if (!World.Buildings.IsAlive(s)) continue;
                ref readonly Building b = ref World.Buildings.items[s];
                var gap = World.FootGap(b, p); float dx = gap.x, dy = gap.y;
                float d = (float)Math.Sqrt(dx * dx + dy * dy);
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best < 0) return $"{verb} with no building on the map";
            ref readonly Building nb = ref World.Buildings.items[best];
            string name = Content.Tables.Buildings[nb.Kind].Name;
            var sockets = new List<Socket>();
            World.SocketsOf(best, sockets);
            string sock = $"it has no {(input ? "input" : "output")} socket";
            float sd = float.MaxValue;
            foreach (var so in sockets)
            {
                if (so.In != input) continue;
                float d = Vec2.Dist(so.Pos, p);
                if (d < sd) { sd = d; sock = $"nearest {(input ? "input" : "output")} socket {Sides.Names[so.Side]} at {so.Pos}{(so.Free ? "" : " (taken)")}"; }
            }
            return $"{verb} {bestD:0.0} m from {name} (id {nb.Id}), {sock}";
        }

        /// <summary>A tree's grove is its id without the last _number: woods_n_3 is grove woods_n, woods_wood_12_7 is woods_wood_12, woods_n is woods_n.</summary>
        internal static string GroveOf(string id)
        {
            int cut = id.LastIndexOf('_');
            if (cut <= 0 || cut == id.Length - 1) return id;
            for (int i = cut + 1; i < id.Length; i++) if (id[i] < '0' || id[i] > '9') return id;
            return id.Substring(0, cut);
        }

        /// <summary>Places the map's prebuilt list for free with the normal rules (snap, no overlap). Fails naming the entry that cannot go.</summary>
        /// <summary>19 Nov night: a tower's fill of one chosen ammo, its share of the hopper.</summary>
        void FillWith(int id, string kind, int i, string ammo, float share)
        {
            int item = Content.Tables.Items.Find(ammo);
            if (item < 0) throw new ContentException($"prebuilt buildings[{i}] {kind}: unknown ammo {ammo}");
            if (!World.Buildings.TryResolve(id, out int s)) return;
            ref Building b = ref World.Buildings.items[s];
            var k = Content.Tables.Buildings[b.Kind];
            if (k.Role != BuildingRole.Tower || item >= k.FeedByItem.Length || k.FeedByItem[item] == null) throw new ContentException($"prebuilt buildings[{i}] {kind}: does not take {ammo}");
            int n = (int)Math.Round(k.HopperMax * Math.Max(0f, Math.Min(1f, share)));
            b.Stock[item] += n; b.StockTotal += n;
            if (n > 0) b.Ammo = item;
        }

        /// <summary>How many steps of this building's ladder lead up to its last step of this material; 0 when none is of it (or material 0).</summary>
        int StepsToMaterial(in Building b, int material)
        {
            var ladder = Content.Tables.Buildings[b.Kind].Tiers;
            int n = 0;
            for (int s = 0; ladder != null && s < ladder.Length; s++) if (material > 0 && ladder[s].Material == material) n = s + 1;
            return n;
        }

        /// <summary>19 Nov night: the start set's choices on a placed building: steps, focus, target rule, filter, paused.</summary>
        void PrebuiltChoices(Prebuilt p, int i, int id, string kind)
        {
            if (!World.Buildings.TryResolve(id, out int s)) return;
            ref Building b = ref World.Buildings.items[s];
            // FTT-123: "steps" takes that many steps of its ladder, free, whatever they are made of. An older "level" (1 wood, 2 stone, 3 iron)
            // takes every step up to the last one of that material, the plain steps before it included; a kind with no such step stays as built.
            int take = 0;
            if (p.Steps != null && p.Steps.TryGetValue(i, out int steps)) take = steps;
            else if (p.Level != null && p.Level.TryGetValue(i, out int level)) take = StepsToMaterial(b, Math.Min(3, level) - 1);
            for (var tier = World.NextTier(b); tier != null && take > 0; tier = World.NextTier(b), take--) TakeTier(ref b, tier);
            if (p.Focus != null && p.Focus.TryGetValue(i, out string focus))
            {
                int code = FocusCode(focus);
                if (code < 0) throw new ContentException($"prebuilt buildings[{i}] {kind}: unknown focus {focus}");
                b.FocusFirst = code;
            }
            if (p.Rule != null && p.Rule.TryGetValue(i, out string rule))
            {
                if (!Enum.TryParse(rule, true, out Hollowtide.Core.TargetRule tr)) throw new ContentException($"prebuilt buildings[{i}] {kind}: unknown rule {rule}");
                b.Rule = tr;
            }
            if (p.Filter != null && p.Filter.TryGetValue(i, out string filter))
            {
                int item = Content.Tables.Items.Find(filter);
                if (item < 0) throw new ContentException($"prebuilt buildings[{i}] {kind}: unknown filter item {filter}");
                World.SetFilter(id, item);
            }
            if (p.Paused != null && p.Paused.TryGetValue(i, out bool paused)) b.Paused = paused;
        }

        void PlacePrebuilt()
        {
            var p = Map.Prebuilt;
            if (p == null) return;
            var t = Content.Tables;
            if (p.Cleared != null) foreach (var c in p.Cleared) World.LeaveOutNodeAt(c);
            for (int i = 0; i < p.Buildings.Count; i++)
            {
                var (kind, pos0, rot) = p.Buildings[i];
                int k = t.FindBuilding(kind);
                if (k < 0) throw new ContentException($"prebuilt buildings[{i}] {kind}: unknown kind at this ring");
                if (!p.AnyLevel && !LevelReached(t.Buildings[k].Level)) throw new ContentException($"prebuilt buildings[{i}] {kind}: needs core level {t.Buildings[k].Level}, this map starts at {hearthfireLevel}");
                var pos = SnapBuilding(pos0, t.Buildings[k].Size); World.LeaveOutNodesBeneath(t.Buildings[k], pos);   // rules 156: a map authored a camp or mine on its node: the node is left out, it stands beside
                string why = World.CheckBuilding(k, pos, out int node);
                if (why != null) throw new ContentException($"prebuilt buildings[{i}] {kind} at {pos}: {why}");
                int made = World.AddBuilding(k, pos, Rotation(rot), node);
                if (p.Fill.TryGetValue(i, out float fill))
                {
                    if (p.Ammo != null && p.Ammo.TryGetValue(i, out string ammo)) FillWith(made, kind, i, ammo, fill);
                    else World.FillTower(made, fill);
                }
                PrebuiltChoices(p, i, made, kind);
                if (p.Rally.TryGetValue(i, out var rally) && World.Buildings.TryResolve(made, out int rs)) World.Buildings.items[rs].Rally = rally;
                if (p.Item.TryGetValue(i, out string pick))
                {
                    int item = t.Items.Find(pick);
                    if (item < 0) throw new ContentException($"prebuilt buildings[{i}] {kind}: unknown item {pick}");
                    if (t.Buildings[k].Role != BuildingRole.Unloader) throw new ContentException($"prebuilt buildings[{i}] {kind}: \"item\" is only for an unloader");
                    if (World.Buildings.TryResolve(made, out int us)) World.Buildings.items[us].UnloaderItem = item;
                }
            }
            for (int i = 0; i < p.Splitters.Count; i++)
            {
                var pos = SnapTile(p.Splitters[i].pos);
                string why = World.CheckSplitter(pos);
                if (why != null) throw new ContentException($"prebuilt splitters[{i}] at {pos}: {why}");
                World.AddSplitter(pos, Rotation(p.Splitters[i].rotation));
            }
            // Every belt that cannot go is named at once (each with its reason), so a map is fixed in one pass.
            var bad = new List<string>();
            for (int i = 0; i < p.Belts.Count; i++)
            {
                var pts = new List<Vec2>();
                foreach (var q in p.Belts[i]) pts.Add(SnapTile(q));
                string why = World.CheckBelt(pts, out _, p.WaterBelts != null && p.WaterBelts.Contains(i));
                if (why != null)
                {
                    string where = pts.Count == 0 ? "" : why == "no_output" ? ", " + NearestSocketNote(pts[0], false, "starts") : ", " + NearestSocketNote(pts[pts.Count - 1], true, "ends");
                    bad.Add($"prebuilt belts[{i}] from {(pts.Count > 0 ? pts[0].ToString() : "nowhere")} to {(pts.Count > 0 ? pts[pts.Count - 1].ToString() : "nowhere")}: {why}{where}");
                    continue;
                }
                World.LayingWater = p.WaterBelts != null && p.WaterBelts.Contains(i);
                World.AddBelt(pts);
                World.LayingWater = false;
            }
            if (bad.Count > 0) throw new ContentException(string.Join("; ", bad));
            if (p.Units != null)
                for (int i = 0; i < p.Units.Count; i++)
                {
                    // 16 Nov, the abbey: a unit already standing (its one mage), on the spot given, not counted against any barracks.
                    var (kind, at) = p.Units[i];
                    int uk = t.FindUnit(kind);
                    if (uk < 0) throw new ContentException($"prebuilt units[{i}] {kind}: unknown unit kind at this ring");
                    if (World.SpawnUnit(uk, at, at) == 0) throw new ContentException($"prebuilt units[{i}] {kind} at {at}: no room");
                }
            for (int i = 0; i < p.Walls.Count; i++)
            {
                var (from, to, kind, hp) = p.Walls[i];
                int k = t.FindWall(kind);
                if (k < 0) throw new ContentException($"prebuilt walls[{i}] {kind}: unknown kind at this ring");
                var plan = new List<WallPiece>();
                string why = World.PlanWall(k, World.Grid.SnapCorner(from), World.Grid.SnapCorner(to), -1, plan);
                if (why != null) throw new ContentException($"prebuilt walls[{i}] {kind} from {from} to {to}: {why}");
                foreach (var piece in plan)
                {
                    if (!WallPieces.Lays(piece.Status)) continue;
                    if (piece.ReplacesWall != 0) World.Remove(piece.ReplacesWall, false, events); // a gate listed after the line it stands in
                    int id = World.AddWall(k, piece.From, piece.To);
                    if (hp > 0) World.SetWallHealth(id, hp);
                }
            }
            if (p.Traps != null)
                for (int i = 0; i < p.Traps.Count; i++)
                {
                    var (kind, from, to) = p.Traps[i];
                    var r = DoPlaceTrap(new PlaceTrap(kind, from, to), true);   // FTT-419: the same laying the player's drag does, paid from the start pile
                    if (!r.Ok) throw new ContentException($"prebuilt traps[{i}] {kind} from {from} to {to}: {r.Reason}");
                }
        }
    }
}
