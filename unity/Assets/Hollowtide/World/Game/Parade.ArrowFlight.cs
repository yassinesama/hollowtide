using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "arrowstun" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_arrowfire = Scene("arrowfire", "maps/test-flat-arena", "proof", "-", "240", p => p.ArrowFlightScene("fire_arrow", "wraith", 1, "fireArrow", "fireBolt", "fireVolley"));  // 26 Nov (FTT-214): the fire arrow from three towers, in the air and on the wraith
        internal static readonly bool Scene_arrowstun = Scene("arrowstun", "maps/test-flat-arena", "proof", "-", "240", p => p.ArrowFlightScene("stun_arrow", "war_drummer", 8, "stunArrow", "stunBolt", "stunVolley"));  // 26 Nov (FTT-214): the stun arrow from three towers, in the air and on the war drummer

        // FTT-214: the fire and the stun arrow. An arrow tower is loaded with one kind (the rules' DebugKeepHoppers keeps it topped up),
        // a monster stands in its reach, and four sides are taken of the arrow in the air, then of the monster burning or stunned (the
        // fire arrow at a wraith, which only fire hurts; the stun arrow at a war drummer). Not yet run: see the card.
        IEnumerator ArrowFlightScene(string arrow, string monster, int effectBit, params string[] shotNames)
        {
            // parade limit: 240
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugGive { item = "wood", count = 500 }, "wood");
            Send(new DebugGive { item = "block", count = 500 }, "block");
            GrantPriceOf("arrow_tower", "ballista_mast", "volley_tower");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            yield return new WaitForSeconds(0.5f);
            // 26 Nov (shift-audit's red run: the ballista and the volley tower fired 0 shots at a wraith that walked past in 7 s: they shoot
            // once in three and in two and a half seconds, the arrow tower three times as fast): the three towers stand 6 m from the fire,
            // so the monster, which walks to the fire and stays to hit it, stands in reach of every one of them for the whole run.
            var towers = new[] { ("arrow_tower", new Vector2(-6f, -6f)), ("ballista_mast", new Vector2(6f, 6f)), ("volley_tower", new Vector2(-6f, 6f)) };
            foreach (var (tower, off) in towers)
            {
                var spot = RealSim.SnapBuilding(new Vector2(Cur.HearthX + off.x, Cur.HearthY + off.y), 2f);
                string refused = null;
                ui.Send(new PlaceBuilding { kind = tower, pos = spot, byPlayer = true }, r => { if (!r.ok) refused = r.reason ?? "refused"; });
                bool Built()
                {
                    for (int i2 = 0; i2 < Cur.BuildingCount; i2++)
                        if (Vector2.Distance(new Vector2(Cur.BuildingX[i2], Cur.BuildingY[i2]), spot) < 1.5f)
                        {
                            for (int k = 0; k < Cur.SiteCount; k++) if (Cur.SiteId[k] == Cur.BuildingId[i2]) return false;
                            return true;
                        }
                    return false;
                }
                yield return WaitFor(() => refused != null || Built(), 15f);
                Check($"the {tower} stands", refused == null && Built(), refused ?? "built");
            }
            Vector3? drawnAt = null;
            System.Action<int, Vector2, Vector3, float> seenDrawn = (src, from, pos, t) => drawnAt = pos;
            ProjectileRenderer.Drawn += seenDrawn;
            // One arrow a scene (card FTT-214, Codex): DebugKeepHoppers tops a tower up without emptying it, so a second arrow in the same run
            // would find the hoppers full of the first and fire that. A fresh run has empty towers.
            string keepWhy = null;
            runner.Ask(() => runner.Sim is RealSim real ? (real.Apply(new Hollowtide.Game.DebugKeepHoppers(arrow), out var why) ? "ok" : why) : "no sim", r => keepWhy = r?.ToString());
            yield return WaitFor(() => keepWhy != null, 5f);
            Check($"{arrow}: the towers are loaded with it", keepWhy == "ok", keepWhy ?? "no answer");
            yield return new WaitForSeconds(1.2f);
            Spawn(monster, Cur.HearthX, Cur.HearthY + 14f, 1, 1f);
            int slot = -1;
            yield return WaitFor(() => { slot = FirstOf(monster); return slot >= 0; }, 10f);
            Check($"{monster} is there", slot >= 0, $"slot {slot}");
            var shots = runner.Sim.ProjectileNames;
            // Each tower's own shot in the air: the arrow, the bolt, the volley, told apart by the rules' name for the shot.
            foreach (string shot in shotNames)
            {
                int shotKind = -1; for (int i3 = 0; i3 < shots.Count; i3++) if (shots[i3] == shot) shotKind = i3;
                bool Flying() { for (int i4 = 0; i4 < Cur.ProjectileCount; i4++) if (Cur.ProjKind[i4] == shotKind) return true; return false; }
                if (FirstOf(monster) < 0) Spawn(monster, Cur.HearthX, Cur.HearthY + 14f, 1, 1f);   // one ballista bolt (120) can end it: another walks in
                drawnAt = null;
                string dir = ShotDir("arrowflight-" + shot);
                // 26 Nov (build 61efc70c red: the volley fired 0 shots by tick 1140): the slower towers get 90 s, and a target walks in again whenever
                // the last one is dead, so a tower that shoots once in three seconds always has something to aim at.
                float nextSpawn = 0f;
                yield return WaitFor(() => { if (shotKind >= 0 && !Flying() && FirstOf(monster) < 0 && Time.time > nextSpawn) { nextSpawn = Time.time + 3f; Spawn(monster, Cur.HearthX, Cur.HearthY + 14f, 1, 1f); } return shotKind >= 0 && Flying() && drawnAt.HasValue; }, 90f);
                Check($"{shot} is in the air (shot {shotKind})", shotKind >= 0 && Flying(), shotKind < 0 ? "the rules have no such shot" : $"{Cur.ProjectileCount} shots at tick {Cur.Tick}");
                if (shotKind >= 0 && Flying() && drawnAt.HasValue) yield return PhotoAround(dir, "1-in-flight", drawnAt.Value, 4f);
                ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            }
            slot = FirstOf(monster);
            yield return WaitFor(() => { slot = FirstOf(monster); return slot >= 0 && (Cur.Enemies.Effects[slot] & effectBit) != 0; }, 20f);
            bool marked = slot >= 0 && (Cur.Enemies.Effects[slot] & effectBit) != 0;
            Check($"{arrow}: the {monster} shows its own effect", marked, marked ? $"effect bits {Cur.Enemies.Effects[slot]}" : $"effect bit {effectBit} not set in 20 s");
            if (marked) yield return PhotoAround(ShotDir("arrowflight-" + arrow), "2-hit", WorldKit.ToWorld(Cur.Enemies.X[slot], Cur.Enemies.Y[slot], 1.2f), 5f);
            ui.Send(new SetSpeed { speed = 1 }, _ => { }); runner.SetSpeed(1);
            ProjectileRenderer.Drawn -= seenDrawn;
            runner.Ask(() => runner.Sim is RealSim real ? (real.Apply(new Hollowtide.Game.DebugKeepHoppers(""), out var why) ? "ok" : why) : "no sim", _ => { });
        }
    }
}
