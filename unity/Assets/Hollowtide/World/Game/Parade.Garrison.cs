using System.Collections;
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-310 (27 Nov, his "the barracks shows how many are inside by day, they come out at dusk and stroll, at night they run to a monster, at
    // dawn they go home"): the three proof scenes of the garrison. All three build the same barracks fed by belts (wood, coal and fish from
    // storehouses), ask for 2 warriors, 2 archers and 1 mage (29 Nov, year 1 balance FTT-517: dearer soldiers, a storehouse holds 60 of a kind), and wait until the rules say they are all inside. The counts are read from the
    // rules' own picture (snapshot BuildingGarrisonInside, BuildingDoorOpen, BuildingBellRinging, UnitBarracks), never worked out here.
    public sealed partial class Parade
    {
        internal static readonly bool Scene_garrisonday = Scene("garrisonday", "maps/test-flat-arena", "proof", "-", "330", p => p.GarrisonDayScene());  // 27 Nov (FTT-310): the scene makes 13 soldiers first, then plays its day, dusk or night
        internal static readonly bool Scene_garrisondusk = Scene("garrisondusk", "maps/test-flat-arena", "proof", "-", "330", p => p.GarrisonDuskScene());  // 27 Nov (FTT-310): the scene makes 13 soldiers first, then plays its day, dusk or night
        internal static readonly bool Scene_garrisonnight = Scene("garrisonnight", "maps/test-flat-arena", "proof", "-", "330", p => p.GarrisonNightScene());  // 27 Nov (FTT-310): the scene makes 13 soldiers first, then plays its day, dusk or night

        int UnitKindOf(string name) { var n = runner.Sim.UnitNames; for (int i = 0; i < n.Count; i++) if (n[i] == name) return i; return -1; }

        int IndexOfBuilding(int id) { for (int i = 0; i < Cur.BuildingCount; i++) if (Cur.BuildingId[i] == id) return i; return -1; }

        // The soldiers of one unit kind inside the barracks, from the rules' picture.
        int InsideOf(int barracksId, string unit)
        {
            int b = IndexOfBuilding(barracksId), kind = UnitKindOf(unit);
            if (b < 0 || kind < 0) return -1;
            int n = 0;
            for (int e = 0; e < RenderSnapshot.MaxGarrison; e++)
                if (Cur.BuildingGarrisonUnit[b * RenderSnapshot.MaxGarrison + e] == kind) n += Cur.BuildingGarrisonInside[b * RenderSnapshot.MaxGarrison + e];
            return n;
        }

        // Soldiers of this barracks standing on the map now (units whose UnitBarracks is its id), their positions.
        List<Vector2> SoldiersOut(int barracksId)
        {
            var list = new List<Vector2>(); var u = Cur.Units;
            for (int i = 0; i < u.High; i++) if (u.Alive[i] && Cur.UnitBarracks[i] == barracksId) list.Add(new Vector2(u.X[i], u.Y[i]));
            return list;
        }

        // A barracks at the hearth's north, fed wood from the west, fish from the east and coal from the north, wanting 2 warriors, 2 archers and 1
        // mages; waits (refilling the storehouses) until all 13 are inside by day. id -1 when it never came to that.
        IEnumerator GarrisonSetup(System.Action<int, Vector2> done)
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            GrantPriceOf("barracks", "storehouse");
            foreach (var it in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = it, count = 800 }, it);
            yield return new WaitForSeconds(0.5f);
            var b0 = new Vector2(Mathf.Round(Cur.HearthX), Mathf.Round(Cur.HearthY) + 16f);
            int id = -1; Vector2 at = default;
            yield return StandBuilding("barracks", b0, 0, (i, p) => { id = i; at = p; });
            Check("the barracks stands", id >= 0, $"id {id}");
            if (id < 0) { done(-1, at); yield break; }
            yield return FeedFrom("wood", b0 + new Vector2(-9f, 0f), OutsideEdge(at, 3));
            yield return FeedFrom("fish", b0 + new Vector2(9f, 0f), OutsideEdge(at, 1));
            yield return FeedFrom("coal", b0 + new Vector2(0f, 9f), OutsideEdge(at, 0));
            foreach (var (unit, count) in new[] { ("warrior", 2), ("archer", 2), ("pyromancer", 1) })
            {
                var want = new Hollowtide.Game.SetGarrisonWanted(id, unit, count);
                string verdict = null;
                runner.Send(want, (ok, reason) => verdict = ok ? "ok" : reason);
                yield return WaitFor(() => verdict != null, 5f);
                Debug.Log($"parade {scene}: wanted {count} {unit}: {verdict}");
            }
            WatchFrom(WorldKit.ToWorld(at.x, at.y, 1.2f));
            Send(new SetSpeed { speed = 3 }, "faster, the soldiers take a while to make");
            float end = Time.time + 240f;
            while (Time.time < end && !(InsideOf(id, "warrior") >= 2 && InsideOf(id, "archer") >= 2 && InsideOf(id, "pyromancer") >= 1))
            {
                yield return new WaitForSeconds(5f);
                RefillStores();
            }
            Send(new SetSpeed { speed = 1 }, "normal speed");
            Debug.Log($"parade {scene}: inside now: {InsideOf(id, "warrior")} warriors, {InsideOf(id, "archer")} archers, {InsideOf(id, "pyromancer")} mages");
            done(id, at);
        }

        // Tops every storehouse of the scene up with what it keeps (the rules refuse what does not fit, which is fine).
        void RefillStores()
        {
            for (int i = 0; i < Cur.BuildingCount; i++)
            {
                if (runner.Sim.BuildingNames[Cur.BuildingKind[i]] != "storehouse" || Cur.BuildingWrecked[i]) continue;
                int sid = Cur.BuildingId[i];
                foreach (var item in new[] { "wood", "fish", "coal" })
                    runner.Send(new Hollowtide.Game.DebugFillStore(sid, item, 30), (ok, reason) => { });
            }
        }

        // Day: 7 shields, 4 bows and 2 lanterns on the counting wall, from the rules' count; four sides.
        IEnumerator GarrisonDayScene()
        {
            string dir = ShotDir("garrisonday");
            int id = -1; Vector2 at = default;
            yield return GarrisonSetup((i, p) => { id = i; at = p; });
            if (id < 0) yield break;
            yield return new WaitForSeconds(1f);
            var g = WorldGame.Current;
            Check("the counting wall shows exactly the soldiers inside", g.WallShown(id, "warrior") == InsideOf(id, "warrior") && g.WallShown(id, "archer") == InsideOf(id, "archer") && g.WallShown(id, "pyromancer") == InsideOf(id, "pyromancer"),
                  $"rules inside {InsideOf(id, "warrior")} warriors, {InsideOf(id, "archer")} archers, {InsideOf(id, "pyromancer")} mages; wall shows {g.WallShown(id, "warrior")} shields, {g.WallShown(id, "archer")} bows, {g.WallShown(id, "pyromancer")} lanterns");
            Check("7 warriors, 4 archers and 2 mages are inside", InsideOf(id, "warrior") == 7 && InsideOf(id, "archer") == 4 && InsideOf(id, "pyromancer") == 2, $"{InsideOf(id, "warrior")}, {InsideOf(id, "archer")}, {InsideOf(id, "pyromancer")}");
            Check("nobody stands outside by day", SoldiersOut(id).Count == 0, $"{SoldiersOut(id).Count} soldiers on the map");
            yield return PhotoAround(dir, "1-wall-counts", WorldKit.ToWorld(at.x, at.y, 1.2f), 7f);
        }

        // Dusk: the doors open with the wheels turning, the soldiers come out through the door one after the other (none appears away from it) and
        // stroll; at dawn they walk back in and the doors shut. Four sides each time.
        IEnumerator GarrisonDuskScene()
        {
            string dir = ShotDir("garrisondusk");
            int id = -1; Vector2 at = default;
            yield return GarrisonSetup((i, p) => { id = i; at = p; });
            if (id < 0) yield break;
            var g = WorldGame.Current;
            var door = at + new Vector2(0f, -(HalfAt(at).y + 0.5f));   // the door is at the front, south of the footprint
            Send(new DebugSetPhase { phase = "Dusk" }, "dusk");
            var seen = new HashSet<int>(); float farthest = 0f; int sampled = 0; bool doorsOpened = false;
            float end = Time.time + 40f;
            while (Time.time < end && (sampled < 6 || !doorsOpened))
            {
                doorsOpened |= g.DoorsOpen(id) > 0.9f;
                var u = Cur.Units;
                for (int i = 0; i < u.High; i++)
                {
                    if (!u.Alive[i] || Cur.UnitBarracks[i] != id) continue;
                    int uid = SimIds.Unit(i, u.Generation[i]);
                    if (!seen.Add(uid)) continue;
                    sampled++;
                    farthest = Mathf.Max(farthest, Vector2.Distance(new Vector2(u.X[i], u.Y[i]), door));   // where it was first seen
                }
                yield return null;
            }
            Check("the doors opened", doorsOpened, $"doors open to {g.DoorsOpen(id):0.00} now");
            Check("each soldier first appears at the door, none out in the open", sampled >= 6 && farthest <= 3f, $"{sampled} soldiers seen, the farthest first seen {farthest:0.0} m from the door");
            yield return new WaitForSeconds(6f);
            Check("they stroll outside", SoldiersOut(id).Count >= 6, $"{SoldiersOut(id).Count} soldiers on the map");
            yield return PhotoAround(dir, "1-dusk-out", WorldKit.ToWorld(at.x, at.y, 1.2f), 14f);
            Send(new DebugSetPhase { phase = "Day" }, "dawn");
            yield return WaitFor(() => SoldiersOut(id).Count == 0, 60f);
            yield return WaitFor(() => g.DoorsOpen(id) < 0.02f, 10f);
            Check("at dawn they are back inside and the doors are shut", SoldiersOut(id).Count == 0 && g.DoorsOpen(id) < 0.05f, $"{SoldiersOut(id).Count} outside, doors open to {g.DoorsOpen(id):0.00}");
            yield return PhotoAround(dir, "2-dawn-home", WorldKit.ToWorld(at.x, at.y, 1.2f), 8f);
        }

        // Night: a monster crosses the ring, the bell swings and the soldiers run (the run clip) to it. Four sides while they run.
        IEnumerator GarrisonNightScene()
        {
            string dir = ShotDir("garrisonnight");
            int id = -1; Vector2 at = default;
            yield return GarrisonSetup((i, p) => { id = i; at = p; });
            if (id < 0) yield break;
            var g = WorldGame.Current;
            int runsBefore = UnitLook.RunClipsShown;
            Send(new DebugSetPhase { phase = "Night" }, "night");
            Spawn("husk", at.x + 9f, at.y - 6f, 1, 1f);
            yield return WaitFor(() => g.BellSwing(id) > 0.6f, 30f);
            Check("the bell swings while they are called", g.BellSwing(id) > 0.6f, $"bell swing {g.BellSwing(id):0.00}");
            yield return WaitFor(() => UnitLook.RunClipsShown > runsBefore + 20, 30f);
            Check("the soldiers run (the run clip), they do not walk", UnitLook.RunClipsShown > runsBefore + 20, $"{UnitLook.RunClipsShown - runsBefore} run frames shown");
            yield return PhotoAround(dir, "1-night-run", WorldKit.ToWorld(at.x + 4f, at.y - 3f, 1.2f), 12f);
        }
    }
}
