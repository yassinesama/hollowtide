using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "enemykinds" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_enemykinds = Scene("enemykinds", "maps/abbey", "proof", "-", "180", p => p.EnemyKindsScene());

        // enemykinds -map maps/abbey (19 Nov, Yassine: "why are we rebuilding the same things over and over?"): every enemy kind in content,
        // whatever draws it, through one list: clickable at its drawn body, its bar above its head, its circle at its feet (walkers), over
        // the rock when it flies over a ridge, a body left where it falls, and nothing left at dawn. One line per kind that misses any.
        IEnumerator EnemyKindsScene()
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            yield return new WaitForSeconds(1f);
            var wg = WorldGame.Current; var names = runner.Sim.EnemyNames; var flying = runner.Sim.EnemyFlying;
            var home = new Vector2(Cur.HeroX, Cur.HeroY);
            // A ridge for the flyers: the tallest drawn rock within 40 m of the hero.
            Vector2 ridge = home; float best = 0f;
            for (float dx = -40f; dx <= 40f; dx += 2f) for (float dy = -40f; dy <= 40f; dy += 2f) { float top = WorldGame.RockTopAt(home.x + dx, home.y + dy); if (top > best) { best = top; ridge = home + new Vector2(dx, dy); } }
            Debug.Log($"parade {scene}: ridge {best:0.0} m at ({ridge.x:0}, {ridge.y:0})");
            var misses = new List<string>(); int tried = 0;
            for (int k = 0; k < names.Count; k++)
            {
                string kind = names[k]; bool flies = flying != null && k < flying.Count && flying[k];
                Send(new SetSpeed { speed = 1 }, "run");
                Send(new DebugKillAllEnemies(), "clear");
                yield return new WaitForSeconds(0.6f);
                var spot = flies && best > 1f ? ridge : home + new Vector2(8f, 24f);
                Spawn(kind, spot.x, spot.y, 1, 1f);
                yield return new WaitForSeconds(1.5f);
                Send(new SetSpeed { speed = 0 }, "pause");
                yield return new WaitForSeconds(0.2f);
                int slot = FirstOf(kind);
                if (slot < 0) { if (kind != "mire_eel" && kind != "drowned") misses.Add($"{kind}: not alive here"); continue; }
                tried++;
                var e = Cur.Enemies;
                WorldGame.LookAt = new Vector2(e.X[slot], e.Y[slot]); WorldGame.LookDistance = 18f;
                yield return null; yield return null; yield return null;
                var lacks = new List<string>();
                var box = BodyPicks.EnemyBox(slot);
                var cam = WorldGame.Current.Rig.Cam;
                float ground = Ground.At(e.X[slot], e.Y[slot]);
                if (!box.HasValue) lacks.Add("no click box");
                else
                {
                    var p = cam.WorldToScreenPoint(box.Value.center);
                    if (!(ui.TryPickEnemy(new Vector2(p.x, p.y), out int id) && id == SimIds.Enemy(slot, e.Generation[slot]))) lacks.Add("a click on it picks something else");
                    if (box.Value.max.y < ground + 0.3f) lacks.Add("bar place under the ground");
                    if (!flies && Mathf.Abs(box.Value.min.y - ground) > 0.6f)
                    {
                        lacks.Add($"feet {box.Value.min.y - ground:0.0} m off the ground (circle)");
                        // 20 Nov: pictured from the side with the numbers, so the cause can be seen (a red nobody could look at stayed red).
                        string shots = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/enemykinds" : "../../../../Logs/enemykinds");
                        System.IO.Directory.CreateDirectory(shots);
                        var rigK = WorldGame.Current.Rig; float yaw0 = rigK.Yaw;
                        rigK.Yaw = 90f; rigK.Jump(WorldKit.ToWorld(e.X[slot], e.Y[slot]), 14f);
                        for (int f = 0; f < 10; f++) yield return null;
                        Photo(System.IO.Path.Combine(shots, kind + "-feet.png"));
                        yield return new WaitForEndOfFrame();
                        float fl = float.MaxValue, fh = float.MinValue;
                        for (int ix = -1; ix <= 1; ix++) for (int iy = -1; iy <= 1; iy++) { float gh2 = Ground.At(e.X[slot] + ix * box.Value.extents.x, e.Y[slot] + iy * box.Value.extents.z); fl = Mathf.Min(fl, gh2); fh = Mathf.Max(fh, gh2); }
                        Debug.Log($"parade {scene}: {kind} feet: box y {box.Value.min.y:0.00} to {box.Value.max.y:0.00}, half width {box.Value.extents.x:0.0} by {box.Value.extents.z:0.0}, ground at its middle {ground:0.00}, under its box from {fl:0.00} to {fh:0.00}; pictured {kind}-feet.png");
                        rigK.Yaw = yaw0;
                    }
                    if (flies && best > 1f)
                    {
                        float rock = WorldGame.RockTopAt(box.Value.center.x, box.Value.center.z);
                        if (rock > 0f && box.Value.min.y < rock - 0.2f) lacks.Add($"inside the rock ({box.Value.min.y:0.0} m under a {rock:0.0} m top)");
                    }
                }
                int bodies0 = (wg.Crowd != null ? wg.Crowd.CorpseCount : 0) + EnemyPresence.LeftCount + (wg.Bosses != null ? wg.Bosses.DyingCount : 0) + (wg.Creatures != null ? wg.Creatures.DyingCount : 0);
                Send(new SetSpeed { speed = 1 }, "run");
                EnemyPresence.WorstRestGap = 0f;
                Send(new DebugKillAllEnemies(), "kill " + kind);
                yield return new WaitForSeconds(1.2f);
                // 19 Nov (Yassine: bats died in the air): a dead flyer's body rests on the ground under it (the rock top over a ridge).
                if (flies && Mathf.Abs(EnemyPresence.WorstRestGap) > 0.1f) lacks.Add($"its body rests {EnemyPresence.WorstRestGap:+0.0;-0.0} m off the ground");
                int bodies1 = (wg.Crowd != null ? wg.Crowd.CorpseCount : 0) + EnemyPresence.LeftCount + (wg.Bosses != null ? wg.Bosses.DyingCount : 0) + (wg.Creatures != null ? wg.Creatures.DyingCount : 0);
                if (bodies1 <= bodies0) lacks.Add("leaves no body");
                if (lacks.Count > 0) misses.Add(kind + ": " + string.Join(", ", lacks));
            }
            Send(new SetSpeed { speed = 1 }, "run");
            Send(new DebugSetPhase { phase = "Day" }, "dawn");
            yield return new WaitForSeconds(2.5f);
            int leftAtDawn = (wg.Crowd != null ? wg.Crowd.CorpseCount : 0) + EnemyPresence.LeftCount;
            Check("every enemy kind: clickable, bar over its head, circle at its feet, over the rock in flight, a body where it fell", tried > 0 && misses.Count == 0, misses.Count == 0 ? $"{tried} kinds, all through" : $"{tried} kinds; " + string.Join("; ", misses));
            Check("every left body is gone at dawn", leftAtDawn == 0, $"{leftAtDawn} still lying 2.5 s after dawn");
        }
    }
}
