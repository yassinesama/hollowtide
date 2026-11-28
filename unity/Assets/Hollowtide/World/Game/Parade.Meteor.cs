using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "meteor" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_meteor = Scene("meteor", "maps/test-flat-arena", "-", "-", "-", p => p.MeteorScene());  // 26 Nov (FTT-093): fixed spots picked from this map (the abbey has no open grass far from its base)

        IEnumerator MeteorScene()
        {
            // parade limit: 120
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            yield return new WaitForSeconds(0.5f);
            int kind = -1; var names = runner.Sim.EnemyNames;
            for (int i = 0; i < names.Count; i++) if (names[i] == "necromancer") kind = i;
            int shotKind = -1; var shots = runner.Sim.ProjectileNames;
            for (int i = 0; i < shots.Count; i++) if (shots[i] == "meteor") shotKind = i;
            Check("necromancer and meteor in this run", kind >= 0 && shotKind >= 0, $"necromancer kind {kind}, meteor shot {shotKind}");
            if (kind < 0) yield break;
            float hx = Cur.HearthX, hy = Cur.HearthY;
            // 26 Nov (his "he shot in the main building so I can't see shit, make it shoot on an empty grass"): a lone watcher (the
            // smallest building, one tile) stands on empty grass as the target and the necromancer stands 13 m from it, inside its 14 m
            // reach, so it throws there at once and the meteor lands on open ground. A building, not a unit: the rules fly the meteor
            // only at a building (FireAtBuilding); at a unit or a wall the hit lands at once with nothing in the air, which is why the
            // fourth run saw no shot. Proved in the rules alone before the run (FTT-093 scratch proof on test-flat-arena: watcher at
            // fire + (-20.5, -20.5), wind-up 3 s, shot in the air 0.65 s, landed on the watcher 29 m from the fire). Fixed spots, picked
            // from the map file; the fire is 22.5 m from the necromancer, past its reach plus the 3 m a stuck thrower adds. Daylight: at
            // night a lone necromancer walks in to the fire whatever stands near it (rules 79, OnlySiegeLeft).
            var bait = new Vector2(hx - 21f, hy - 21f);
            var start = new Vector2(hx - 8f, hy - 21f);
            string Refused(Vector2 at, float freeOfStructures)
            {
                var map = runner.Map;
                if (map == null || map.GridCell <= 0f) return "no map grid";
                for (int ix = -1; ix <= 1; ix++)
                    for (int iy = -1; iy <= 1; iy++)
                    {
                        float x = at.x + ix * 4f, y = at.y + iy * 4f;
                        if (x < map.GridOriginX || y < map.GridOriginY || x >= map.GridOriginX + map.GridWidth * map.GridCell || y >= map.GridOriginY + map.GridHeight * map.GridCell)
                            return $"off the map at {x:0},{y:0} (map {map.GridOriginX:0},{map.GridOriginY:0} to {map.GridOriginX + map.GridWidth * map.GridCell:0},{map.GridOriginY + map.GridHeight * map.GridCell:0})";
                        byte t = map.TerrainAt(x, y);
                        if (t != 0) return $"ground at {x:0},{y:0} is {(t == 1 ? "water" : t == 2 ? "freezing water" : t == 3 ? "rock" : t == 4 ? "forest" : "type " + t)}";
                    }
                for (int i = 0; i < Cur.BuildingCount; i++)
                {
                    float d = Vector2.Distance(new Vector2(Cur.BuildingX[i], Cur.BuildingY[i]), at);
                    if (d < freeOfStructures) return $"building {Cur.BuildingId[i]} at {Cur.BuildingX[i]:0},{Cur.BuildingY[i]:0}, {d:0.0} m away (needs {freeOfStructures:0})";
                }
                for (int i = 0; i < Cur.WallCount; i++)
                {
                    float d = Mathf.Min(Vector2.Distance(new Vector2(Cur.WallFromX[i], Cur.WallFromY[i]), at), Vector2.Distance(new Vector2(Cur.WallToX[i], Cur.WallToY[i]), at));
                    if (d < freeOfStructures) return $"wall {Cur.WallId[i]}, {d:0.0} m away (needs {freeOfStructures:0})";
                }
                return null;
            }
            string whyBait = Refused(bait, 16f), whyStart = Refused(start, 20f);
            Check("the bait's spot is open grass", whyBait == null, whyBait ?? $"bait at {bait.x:0},{bait.y:0}");
            Check("the necromancer's spot is open grass", whyStart == null, whyStart ?? $"necromancer at {start.x:0},{start.y:0}");
            if (whyBait != null || whyStart != null) yield break;
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugGive { item = "wood", count = 500 }, "wood");
            Send(new DebugGive { item = "block", count = 500 }, "block");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            var targetAt = RealSim.SnapBuilding(bait, 1f);
            string placeRefused = null;
            ui.Send(new PlaceBuilding { kind = "watcher", pos = targetAt, byPlayer = true }, r => { if (!r.ok) placeRefused = r.reason ?? "refused"; });
            int targetId = 0;
            bool Built()
            {
                for (int i = 0; i < Cur.BuildingCount; i++)
                    if (Vector2.Distance(new Vector2(Cur.BuildingX[i], Cur.BuildingY[i]), targetAt) < 1f)
                    {
                        for (int k2 = 0; k2 < Cur.SiteCount; k2++) if (Cur.SiteId[k2] == Cur.BuildingId[i]) return false;
                        targetId = Cur.BuildingId[i]; return true;
                    }
                return false;
            }
            yield return WaitFor(() => placeRefused != null || Built(), 10f);
            Check("the target stands on the grass", placeRefused == null && targetId != 0, placeRefused != null ? $"watcher refused: {placeRefused}" : targetId != 0 ? $"watcher {targetId} at {targetAt.x:0.0},{targetAt.y:0.0}" : "watcher not built in 10 s");
            if (placeRefused != null || targetId == 0) yield break;
            Spawn("necromancer", start.x, start.y, 1, 1f);
            int slot = -1;
            yield return WaitFor(() => { var e = Cur.Enemies; for (int i = 0; i < e.High; i++) if (e.Alive[i] && e.Kind[i] == kind) { slot = i; return true; } return false; }, 10f);
            Check("necromancer there", slot >= 0, $"slot {slot}");
            if (slot < 0) yield break;
            var rig = WorldGame.Current.Rig; rig.Locked = false;
            Vector3 Body() => WorldKit.ToWorld(Cur.Enemies.X[slot], Cur.Enemies.Y[slot]);
            float Grown() => Cur.Enemies.Alive[slot] ? Cur.Enemies.Charge01[slot] : 0f;
            rig.Jump(Body() + Vector3.up * 2f, 14f);
            yield return WaitFor(() => { rig.Jump(Body() + Vector3.up * 2f, 14f); return Grown() > 0f; }, 40f);
            Check("its wind-up starts", Grown() > 0f, $"wind-up {Grown():0.00} at tick {Cur.Tick}");
            if (Grown() <= 0f) yield break;
            string dir = ShotDir("meteor");
            int drawnBefore = WorldGame.WindupsDrawn;
            foreach (var moment in new[] { 0.12f, 0.3f, 0.5f, 0.97f })
            {
                yield return WaitFor(() => Grown() >= moment, 5f);
                Pause();
                for (int f = 0; f < 4; f++) { FrameCap.Stir(); yield return null; }
                Photo(System.IO.Path.Combine(dir, $"grow-{Mathf.RoundToInt(moment * 100):000}.png"));
                Debug.Log($"parade {scene}: picture at wind-up {Grown():0.00}");
                yield return new WaitForEndOfFrame(); yield return null;
                if (moment > 0.9f) yield return PhotoAround(dir, "full", Body() + Vector3.up * 3.7f, 9f);
                ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            }
            Check("the meteor grows over it", WorldGame.WindupsDrawn > drawnBefore, $"{WorldGame.WindupsDrawn - drawnBefore} frames drawn growing");
            // The flight: the first frame a meteor is in the air.
            bool Flying() { for (int i = 0; i < Cur.ProjectileCount; i++) if (Cur.ProjKind[i] == shotKind) return true; return false; }
            yield return WaitFor(Flying, 5f);
            bool flew = Flying();
            // 26 Nov (card meteor-look): four pictures of the one throw from the playing camera's height (16 m): leaving the hands, mid
            // flight, the moment of impact, just after. The game is paused for each picture (a flight is about a second) and goes on after.
            const float PlayHeight = 16f;
            Vector2 last = targetAt; bool seen = true;   // until the meteor is seen, the camera looks at its target
            bool Track() { for (int i = 0; i < Cur.ProjectileCount; i++) if (Cur.ProjKind[i] == shotKind) { last = new Vector2(Cur.ProjX[i], Cur.ProjY[i]); seen = true; return true; } return false; }
            float Share() { for (int i = 0; i < Cur.ProjectileCount; i++) if (Cur.ProjKind[i] == shotKind) { float d = Vector2.Distance(new Vector2(Cur.ProjStartX[i], Cur.ProjStartY[i]), last); float all = d + Vector2.Distance(last, new Vector2(Cur.ProjTargetX[i], Cur.ProjTargetY[i])); return all > 0.01f ? d / all : 1f; } return 1f; }
            // 26 Nov (FTT-148, build 23:52: the mid flight picture aimed at the ground under the meteor and its trail ran off the top):
            // the camera aims at where the meteor is DRAWN, high in its arc (ProjectileRenderer.Drawn, the only shot in the air here).
            Vector3? drawnAt = null;
            System.Action<int, Vector2, Vector3, float> seenDrawn = (src, from, pos, t) => drawnAt = pos;
            ProjectileRenderer.Drawn += seenDrawn;
            IEnumerator Snap(string name)
            {
                Pause();
                rig.Jump(Flying() && drawnAt.HasValue ? drawnAt.Value : WorldKit.ToWorld(last.x, last.y), PlayHeight);
                for (int f = 0; f < 4; f++) { FrameCap.Stir(); yield return null; }
                Photo(System.IO.Path.Combine(dir, name + ".png"));
                yield return new WaitForEndOfFrame();
                ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            }
            if (flew) { Track(); yield return Snap("1-hands"); }
            Check("thrown from the ball", flew, flew ? "in the air" : "no meteor shot seen in 5 s after the wind-up");
            if (flew)
            {
                // 26 Nov (build 7872bdb6: the mid flight picture missed the meteor, it is 0.65 s in the air): the game is paused in the
                // same frame the meteor is seen a third of the way, not a frame later.
                yield return WaitFor(() => { Track(); bool now = !Flying() || Share() >= 0.35f; if (now && Flying()) Pause(); return now; }, 8f);
                if (Flying()) yield return Snap("2-mid-flight");
            }
            int debrisBefore = WorldGame.DebrisThrown;
            yield return WaitFor(() => { Track(); if (seen) rig.Jump(WorldKit.ToWorld(last.x, last.y), PlayHeight); return WorldGame.DebrisThrown > debrisBefore; }, 8f);
            if (WorldGame.DebrisThrown > debrisBefore)
            {
                yield return Snap("3-impact");
                yield return new WaitForSeconds(0.7f);
                yield return Snap("4-after");
            }
            ProjectileRenderer.Drawn -= seenDrawn;
            Check("lands with its stones thrown out", WorldGame.DebrisThrown > debrisBefore, $"{WorldGame.DebrisThrown - debrisBefore} pieces thrown");
        }
    }
}
