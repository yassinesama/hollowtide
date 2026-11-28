using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "picks" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_picks = Scene("picks", "maps/test-flat-arena", "-", "-", "-", p => p.Picks());

        IEnumerator Picks()
        {
            // 19 Nov (design: the posed kinds had no click box since they were added): every enemy kind in content, one at a time,
            // spawned near the hero, paused, clicked at its drawn middle; the click must pick that body. The bat is pictured.
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/picks" : "../../../../Logs/picks");
            System.IO.Directory.CreateDirectory(dir);
            // 12:44 run: a bat went for the fire and ended the run ("run_over"), so every later kind was refused: the fire and the hero hold.
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            var home = ui.State.hero.pos;
            var names = runner.Sim.EnemyNames;
            var missed = new List<string>(); int tried = 0;
            for (int k = 0; k < names.Count; k++)
            {
                string kind = names[k];
                Send(new SetSpeed { speed = 1 }, "run");
                Send(new DebugKillAllEnemies(), "clear");
                yield return new WaitForSeconds(0.6f);
                // 12:55 run: the bat (35 life) was gone in 1.2 s, most likely the hero's own shots at 12 m: spawned out of his reach now.
                Spawn(kind, home.x + 8f, home.y + 24f, 1, 1f);
                yield return new WaitForSeconds(1.2f);
                Send(new SetSpeed { speed = 0 }, "pause");   // it stands still while it is clicked
                yield return new WaitForSeconds(0.2f);
                int slot = FirstOf(kind);
                if (slot < 0) { Debug.Log($"parade {scene}: pick {kind}: did not stand here (a swimmer on land?), not counted"); if (kind != "mire_eel" && kind != "drowned") missed.Add(kind + " (not alive to click)"); continue; }
                tried++;
                var e = Cur.Enemies;
                WorldGame.LookAt = new Vector2(e.X[slot], e.Y[slot]); WorldGame.LookDistance = 16f;
                yield return null; yield return null; yield return null;
                var box = BodyPicks.EnemyBox(slot);
                var cam = WorldGame.Current.Rig.Cam;
                if (kind == "bat") { Photo(System.IO.Path.Combine(dir, "1-bat.png")); yield return new WaitForEndOfFrame(); }
                if (!box.HasValue || cam == null) { missed.Add(kind + " (no body box)"); continue; }
                var p = cam.WorldToScreenPoint(box.Value.center);
                bool got = ui.TryPickEnemy(new Vector2(p.x, p.y), out int id);
                int want = SimIds.Enemy(slot, e.Generation[slot]);
                if (!(got && id == want)) missed.Add($"{kind} (click at ({p.x:F0}, {p.y:F0}) picked {(got ? id.ToString() : "nothing")})");
            }
            Send(new SetSpeed { speed = 1 }, "run");
            Check("every enemy kind is picked by a click on its drawn body", tried > 0 && missed.Count == 0, missed.Count == 0 ? $"{tried} kinds, each picked" : $"{tried} kinds tried; missed: " + string.Join(", ", missed));
            {
                var c = Cur;
                WorldGame.LookAt = new Vector2(c.HeroX, c.HeroY); WorldGame.LookDistance = 12f;
                yield return null; yield return null;
                var box = BodyPicks.Hero?.Invoke();
                var cam = WorldGame.Current.Rig.Cam;
                bool over = box.HasValue && cam != null && ui.IsOverHero((Vector2)cam.WorldToScreenPoint(box.Value.center));
                Check("pick hero", over, box.HasValue ? "a click at his middle is over him" : "no hero body box");
            }
            Send(new SetSpeed { speed = 1 }, "resume");
        }
    }
}
