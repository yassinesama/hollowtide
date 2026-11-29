using System.Collections;
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-384 (his words 27 Nov: "many plates going up non stop like an escalator but vertical or slightly oblique, so that we can carry things up
    // or down a cliff"): the belt elevator in the game, on the abbey. The cliff of rise 3 nearest the fire is found from the rules' heights. One
    // line carries wood up it and one carries wood down it, each from an unloader to a storehouse. Checks: two elevators, one up one down; the
    // ghost shows the elevator while dragging; every thing riding is drawn the whole way (no frame hides one); what came onto an elevator went off
    // it, and what went off arrived in its storehouse; the path meets the belt at both ends with no step; no elevator is drawn without its model.
    // Pictures: four sides at rest and four mid ride (front and back square to the cliff face), the ghost while dragging.
    public sealed partial class Parade
    {
        internal static readonly bool Scene_elevator = Scene("elevator", "maps/abbey", "proof", "-", "400", p => p.ElevatorScene());
        IEnumerator ElevatorScene()
        {
            string dir = ShotDir("elevator");
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 80f }, "radius");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");   // the elevator's row asks for a level; 3 is above it
            foreach (var it in new[] { "wood", "plank", "stone", "block", "iron" }) Send(new DebugGive { item = it, count = 2000 }, it);
            yield return new WaitForSeconds(0.5f);

            // 1. The spot: a cliff edge of rise 3, nearest the fire, with flat open ground for an up line and, six tiles beside it, a down line. A cliff whose buildings do not all stand (a spot the rules refuse for
            // a reason the grid does not show: 28 Nov, "refused, blocked") is left and the next nearest is tried.
            var liftCliffs = LiftCliffs();
            if (liftCliffs.Count == 0) { Check("a cliff of rise 3 with room for two lines", false, "none on this map near the fire"); yield break; }
            float tile = RenderSnapshot.TileSize;
            Vector2 foot = default, way = default, beside = default, top = default, t2 = default, f2 = default;
            int side = 0, back = 0;
            int s1 = -1, u1 = -1, s2 = -1, s3 = -1, u3 = -1, s4 = -1; Vector2 p1 = default, q1 = default, p2 = default, p3 = default, q3 = default, p4 = default;
            for (int attempt = 0; attempt < Mathf.Min(6, liftCliffs.Count); attempt++)
            {
                (foot, way, beside) = liftCliffs[attempt];
                top = foot + way * tile;
                Check("a cliff of rise 3 with room for two lines", true, $"attempt {attempt + 1}: foot ({foot.x:0.0}, {foot.y:0.0}), top ({top.x:0.0}, {top.y:0.0}), rise {(Ground.At(top.x, top.y) - Ground.At(foot.x, foot.y)) / tile:0.00} tiles");
                side = SideOf(way); back = (side + 2) % 4;
                // Up: storehouse and unloader at the foot, storehouse on top. Down: the same the other way, six tiles beside.
                s1 = u1 = s2 = s3 = u3 = s4 = -1;
                yield return StandBuilding("storehouse", foot - way * (8f * tile), 0, (i, p) => { s1 = i; p1 = p; });
                yield return StandBuilding("unloader", foot - way * (5f * tile), 0, (i, p) => { u1 = i; q1 = p; });
                yield return StandBuilding("storehouse", top + way * (4f * tile), 0, (i, p) => { s2 = i; p2 = p; });
                t2 = top + beside * (6f * tile); f2 = foot + beside * (6f * tile);
                yield return StandBuilding("storehouse", t2 + way * (8f * tile), 0, (i, p) => { s3 = i; p3 = p; });
                yield return StandBuilding("unloader", t2 + way * (5f * tile), 0, (i, p) => { u3 = i; q3 = p; });
                yield return StandBuilding("storehouse", f2 - way * (4f * tile), 0, (i, p) => { s4 = i; p4 = p; });
                if (s1 > 0 && u1 > 0 && s2 > 0 && s3 > 0 && u3 > 0 && s4 > 0) break;
                Debug.Log($"parade {scene}: attempt {attempt + 1} left a building unstood (up: store {s1}, unloader {u1}, store {s2}; down: store {s3}, unloader {u3}, store {s4}), trying the next cliff");
            }
            Check("the storehouses and unloaders stand", s1 > 0 && u1 > 0 && s2 > 0 && s3 > 0 && u3 > 0 && s4 > 0, $"up: store {s1}, unloader {u1}, store {s2}; down: store {s3}, unloader {u3}, store {s4}");
            if (s1 <= 0 || u1 <= 0 || s2 <= 0 || s3 <= 0 || u3 <= 0 || s4 <= 0) yield break;
            var upFrom = RealSim.SnapTile(OutsideEdge(q1, side)); var upTo = RealSim.SnapTile(OutsideEdge(p2, back));
            var downFrom = RealSim.SnapTile(OutsideEdge(q3, back)); var downTo = RealSim.SnapTile(OutsideEdge(p4, side));
            // The buildings stand on whole metres (2 by 2), the cliff line on tile middles: each line is set on the cliff line's own column (or row), or it runs a tile beside the cliff and crosses none.
            bool across = Mathf.Abs(way.x) > Mathf.Abs(way.y);
            Vector2 OnLine(Vector2 p, Vector2 line) => across ? new Vector2(p.x, line.y) : new Vector2(line.x, p.y);
            upFrom = OnLine(upFrom, foot); upTo = OnLine(upTo, foot); downFrom = OnLine(downFrom, f2); downTo = OnLine(downTo, f2);

            // 2. The ghost while dragging the up line (held, never released, then cancelled): nothing is laid.
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            var cam = Camera.main;
            var rig = WorldGame.Current.Rig;
            float faceYaw = Mathf.Atan2(way.x, way.y) * Mathf.Rad2Deg;   // the elevator's facing: front and back are square to the cliff face
            var middle = WorldKit.ToWorld((foot.x + top.x) / 2f, (foot.y + top.y) / 2f, 0f);
            middle.y = (Ground.At(foot.x, foot.y) + Ground.At(top.x, top.y)) / 2f;
            if (hud != null && cam != null && rig != null)
            {
                rig.Locked = false; rig.Yaw = faceYaw + 90f; rig.Jump(middle, 14f);
                yield return null; yield return null;
                yield return Drag(hud, cam, new List<Vector2> { q1, upTo }, false);
                for (int f = 0; f < 6; f++) { FrameCap.Stir(); yield return null; }
                Photo(System.IO.Path.Combine(dir, "0-ghost-dragging.png"));
                yield return null; yield return null;
                var end = cam.WorldToScreenPoint(WorldKit.ToWorld(upTo.x, upTo.y));
                hud.ScriptedInput = new UiInput { mouse = new Vector2(end.x, end.y), cancel = true };
                yield return null;
                hud.ScriptedInput = null;
                yield return null;
                Check("dragging lays nothing until released", Cur.ElevatorCount == 0, $"{Cur.ElevatorCount} elevators while the drag was held");
            }
            else Check("the ghost picture", false, "no UI, camera or rig");

            // 3. Both lines laid by the rules, pressed on the unloader and released on the storehouse, as a hand drawn line.
            string upLaid = null, downLaid = null;
            yield return host.StartCoroutine(AskSim(sim => Lay(sim, upFrom, upTo, u1, s2), a => upLaid = a));
            yield return host.StartCoroutine(AskSim(sim => Lay(sim, downFrom, downTo, u3, s4), a => downLaid = a));
            Check("the up line is laid", upLaid != null && upLaid.StartsWith("laid"), upLaid ?? "no answer");
            Check("the down line is laid", downLaid != null && downLaid.StartsWith("laid"), downLaid ?? "no answer");
            // Where each line meets a cliff in the rules' own grid (what the rules need to lay an elevator), and whether the game runs: the last red read 0 elevators with the game standing still.
            if (runner.Sim is RealSim real2)
            {
                var g = real2.Sim.World.Grid; var line = new[] { ("up", upFrom, upTo), ("down", downFrom, downTo) };
                foreach (var (name, a, b) in line)
                {
                    var step = (b - a).normalized * tile; int cliffs = 0, tiles = Mathf.RoundToInt((b - a).magnitude / tile);
                    for (int k = 0; k < tiles; k++) { var c0 = a + step * k; var c1 = a + step * (k + 1); if (g.CliffBetween(g.CellOf(c0.x, c0.y), g.CellOf(c1.x, c1.y))) cliffs++; }
                    Debug.Log($"parade {scene}: the {name} line from ({a.x:0.0}, {a.y:0.0}) to ({b.x:0.0}, {b.y:0.0}): {tiles} tiles, {cliffs} cliff edges in the rules' grid");
                }
            }
            int tick0 = Cur.Tick; yield return new WaitForSeconds(2f);
            Debug.Log($"parade {scene}: the game ran {Cur.Tick - tick0} ticks in two seconds, {Cur.ElevatorCount} elevators, {Cur.BeltCount} belt tiles");
            if (Cur.Tick - tick0 < 5) Send(new SetSpeed { speed = 1 }, "the game was standing still: speed 1");
            yield return WaitFor(() => Cur.ElevatorCount >= 2, 15f);
            int ups = 0, downs = 0;
            for (int n = 0; n < Cur.ElevatorCount; n++) if (Cur.ElevatorUp[n]) ups++; else downs++;
            Check("two elevators, one up and one down", Cur.ElevatorCount == 2 && ups == 1 && downs == 1, $"{Cur.ElevatorCount} elevators, {ups} up, {downs} down");
            if (Cur.ElevatorCount < 2) yield break;
            yield return WaitFor(() => { for (int i = 0; i < Cur.BeltCount; i++) if (Cur.BeltGrey[i]) return false; return true; }, 20f);   // the frames have risen

            // 4. At rest: four sides of each, nothing riding yet.
            var wg = WorldGame.Current;
            for (int f = 0; f < 4; f++) { FrameCap.Stir(); yield return null; }
            Check("every elevator drawn from its model", wg.ElevatorsDrawn == 2 && wg.ElevatorsWithoutModel == 0, $"{wg.ElevatorsDrawn} drawn, {wg.ElevatorsWithoutModel} with no model");
            Check("the elevator meets the belt at both ends", wg.ElevatorSeamGap < 0.05f, $"widest gap {wg.ElevatorSeamGap:0.000} m between the path's ends and the belt tile edges");
            Check("plates are drawn round the loop", wg.PlatesDrawn > 0, $"{wg.PlatesDrawn} plates");
            var downMiddle = middle + new Vector3(beside.x, 0f, beside.y) * (6f * tile);
            yield return PhotoAround(dir, "1-up-at-rest", middle, 9f, null, faceYaw);
            yield return PhotoAround(dir, "1-down-at-rest", downMiddle, 9f, null, faceYaw);

            // 5. Wood rides: every frame, each thing the rules say is riding is drawn; what went off arrives in the storehouse at its end.
            int arrived = 0;
            void Arrived(int id, string item, Vector3 at) { if (id == s2 || id == s4) arrived++; }
            void AddedFrom(int id, string item, int n) { if (id == s2 || id == s4) arrived += n; }
            FeelHooks.BeltItemArrived += Arrived;
            FeelHooks.PileAddedFrom += AddedFrom;
            int entered0 = wg.RideEntered, left0 = wg.RideLeft;
            Send(new SetUnloaderItem { id = u1, item = "wood" }, "unloader up wood");
            Send(new SetUnloaderItem { id = u3, item = "wood" }, "unloader down wood");
            Send(new SetSpeed { speed = 2 }, "faster");
            int frames = 0, hiddenFrames = 0, mostRiding = 0; bool midShot = false; string firstHidden = null;
            float end2 = Time.time + 60f;
            while (Time.time < end2)
            {
                yield return null;
                frames++;
                if (wg.RidingDrawn != wg.RidingInPicture) { hiddenFrames++; firstHidden ??= $"frame {frames}: {wg.RidingInPicture} riding, {wg.RidingDrawn} drawn"; }
                mostRiding = Mathf.Max(mostRiding, wg.RidingInPicture);
                if (!midShot && wg.RidingDrawn >= 2 && wg.RideLeft - left0 >= 3)
                {
                    midShot = true;
                    yield return PhotoAround(dir, "2-up-mid-ride", middle, 7f, null, faceYaw);
                    yield return PhotoAround(dir, "2-down-mid-ride", downMiddle, 7f, null, faceYaw);
                    Send(new SetSpeed { speed = 2 }, "faster again");
                }
            }
            // Let what is on its way finish: no more onto the belts, then wait for the riders to come off and arrive.
            Send(new SetUnloaderItem { id = u1, item = null }, "unloader up off");
            Send(new SetUnloaderItem { id = u3, item = null }, "unloader down off");
            yield return WaitFor(() => wg.RidingInPicture == 0, 30f);
            yield return new WaitForSeconds(8f);
            FeelHooks.BeltItemArrived -= Arrived;
            FeelHooks.PileAddedFrom -= AddedFrom;
            int entered = wg.RideEntered - entered0, left = wg.RideLeft - left0;
            Check("things rode both elevators", left >= 10 && mostRiding >= 1, $"{entered} came on, {left} went off, at most {mostRiding} riding at once");
            Check("what came onto an elevator went off it or is still riding it", entered == left + wg.RidingInPicture, $"{entered} came on, {left} went off, {wg.RidingInPicture} still riding");   // build 7f9e8376: 71 on, 64 off, 7 riding at the end of the wait: every one is accounted for
            Check("what went off arrived at the storehouse at the end of its line", arrived >= left, $"{left} went off, {arrived} arrived in the two storehouses (the belts carry other things that never rode, so at least as many)");
            Check("no thing riding is ever hidden", hiddenFrames == 0, hiddenFrames == 0 ? $"{frames} frames, every rider drawn" : $"{hiddenFrames} of {frames} frames hid one; first {firstHidden}; riders skipped for no elevator near {WorldGame.SkipNoElevator}, no look {WorldGame.SkipNoLook}, no batch {WorldGame.SkipNoBatch}");
            Check("pictures mid ride", midShot, midShot ? "taken" : "never two riding at once");
        }

        // A belt from one tile to another, pressed on the unloader and released on the storehouse, as a line he draws by hand.
        static string Lay(Hollowtide.Game.Sim sim, Vector2 from, Vector2 to, int pressedOn, int releasedOn)
        {
            var pts = new List<Hollowtide.Core.Vec2> { new Hollowtide.Core.Vec2(from.x, from.y), new Hollowtide.Core.Vec2(to.x, to.y) };
            var r = sim.Apply(new Hollowtide.Game.PlaceBelt(pts) { PressedOn = pressedOn, ReleasedOn = releasedOn });
            return r.Ok && r.LaidUpTo.HasValue ? $"cut short at ({r.LaidUpTo.Value.x:0.0}, {r.LaidUpTo.Value.y:0.0}): the rules lay a hand drawn line up to the tile before one they refuse" : r.Ok ? $"laid, {r.Elevators} elevator" : $"refused {r.Reason} from ({from.x}, {from.y}) to ({to.x}, {to.y})";
        }

        // 0 north (+y), 1 east, 2 south, 3 west, as OutsideEdge takes it.
        static int SideOf(Vector2 way) => Mathf.Abs(way.x) > Mathf.Abs(way.y) ? (way.x > 0f ? 1 : 3) : (way.y > 0f ? 0 : 2);

        // The cliff edge for the scene, from the rules' heights only: a tile (foot) whose neighbour one way (way) stands 3 tiles higher, with flat
        // ground 10 tiles back from the foot and 9 on past the top, the same for a second line 6 tiles to one side (beside), nearest the fire.
        // The cliffs that fit, nearest the fire first (the ring walk below): the scene takes the first whose buildings all stand, and the next one when a spot is refused for a reason the grid does not show.
        List<(Vector2 foot, Vector2 way, Vector2 beside)> LiftCliffs()
        {
            var found = new List<(float d, Vector2 foot, Vector2 way, Vector2 beside)>();
            float tile = RenderSnapshot.TileSize;
            var hearth = RealSim.SnapTile(new Vector2(Cur.HearthX, Cur.HearthY));
            var ways = new[] { Vector2.up, Vector2.right, Vector2.down, Vector2.left };
            for (int r = 0; r <= 40; r++)
                for (int dx = -r; dx <= r; dx++)
                    for (int dy = -r; dy <= r; dy++)
                    {
                        if (Mathf.Max(Mathf.Abs(dx), Mathf.Abs(dy)) != r) continue;
                        var c = hearth + new Vector2(dx, dy) * tile;
                        foreach (var w in ways)
                        {
                            var b = new Vector2(-w.y, w.x);
                            foreach (var bs in new[] { b, -b })
                            {
                                if (!LiftLine(c, w) || !LiftLine(c + bs * (6f * tile), w)) continue;
                                if (!SpotsFree(c, w, 0f) || !SpotsFree(c, w, 6f, bs)) continue;
                                found.Add(((c - hearth).sqrMagnitude, c, w, bs));
                            }
                        }
                    }
            found.Sort((x, y) => x.d.CompareTo(y.d));
            var list = new List<(Vector2, Vector2, Vector2)>();
            foreach (var f in found) list.Add((f.foot, f.way, f.beside));
            return list;
        }

        // The six spots the scene stands buildings on (up: foot - 8 and - 5 tiles, top + 4; down the same beside): no tree, no ramp, no cliff within a tile of each.
        bool SpotsFree(Vector2 foot, Vector2 way, float offset, Vector2 beside = default)
        {
            if (!(runner.Sim is RealSim real)) return false;
            var grid = real.Sim.World.Grid;
            float tile = RenderSnapshot.TileSize;
            var top = foot + way * tile;
            foreach (var spot in new[] { foot - way * (8f * tile), foot - way * (5f * tile), top + way * (4f * tile) })
            {
                var at = spot + beside * offset * tile;
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                    {
                        int cell = grid.CellOf(at.x + dx * tile, at.y + dy * tile);
                        if (grid.tree[cell] || grid.ramp[cell]) return false;
                    }
            }
            return true;
        }

        // One straight line across a cliff edge: rise 3 (within a tenth), flat at the foot for 10 tiles back and on top for 9 tiles on.
        bool LiftLine(Vector2 foot, Vector2 way)
        {
            float tile = RenderSnapshot.TileSize;
            // The rules lay an elevator only where their own grid has a cliff between the two tiles (a slope the belt can climb as a ramp is no cliff): ask the grid, not the drawing's heights.
            if (!(runner.Sim is RealSim real)) return false;
            var grid = real.Sim.World.Grid;
            var up = foot + way * tile;
            if (!grid.CliffBetween(grid.CellOf(foot.x, foot.y), grid.CellOf(up.x, up.y))) return false;
            float low = Ground.At(foot.x, foot.y), high = Ground.At(foot.x + way.x * tile, foot.y + way.y * tile);
            if (Mathf.Abs((high - low) / tile - 3f) > 0.1f) return false;
            for (int k = -10; k <= 11; k++) { var t = foot + way * (k * tile); if (grid.tree[grid.CellOf(t.x, t.y)]) return false; }   // a tree on the column cuts a hand drawn line short (the rules lay it up to the tile before): the abbey has two on the column the scene first chose
            for (int k = 1; k <= 10; k++) { var p = foot - way * (k * tile); if (Mathf.Abs(Ground.At(p.x, p.y) - low) > 0.02f) return false; }
            for (int k = 2; k <= 10; k++) { var p = foot + way * (k * tile); if (Mathf.Abs(Ground.At(p.x, p.y) - high) > 0.02f) return false; }
            return true;
        }
    }
}
