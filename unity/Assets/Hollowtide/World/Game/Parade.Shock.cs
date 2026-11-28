using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "shock" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_shock = Scene("shock", "maps/test-flat-arena", "proof", "-", "-", p => p.ShockScene());

        // ---------- the lightning tower's shock and zapped shots (26 Nov, cards FTT-250 and FTT-272) ----------
        // A lightning tower with its feed meets runners: a shocked monster is drawn with the shock (four sides), then a necromancer's meteor
        // and a catapult's stone come in range and are zapped in the air; each zap asks the ShotZapped sound row (by projectile).
        IEnumerator ShockScene()
        {
            // parade limit: 200
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugHeroGodMode { on = true }, "hero immortal");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugSetPhase { phase = "Night" }, "night");
            GrantPriceOf("tesla_tower");
            foreach (var it in new[] { "wood", "plank", "stone", "block", "iron", "copper", "silver" }) Send(new DebugGive { item = it, count = 500 }, it);
            yield return new WaitForSeconds(0.5f);
            var wg = WorldGame.Current; wg.Rig.Locked = false; CameraRig.NoInput = true;
            float hx = Cur.HearthX, hy = Cur.HearthY;
            SoundPlayer.RowsAsked.Clear();
            Send(new PlaceBuilding { kind = "tesla_tower", pos = new Vector2(hx, hy + 12f), byPlayer = true }, "lightning tower");
            yield return new WaitForSeconds(4f);
            Send(new DebugFillHoppers(), "fill");
            Send(new SetSpeed { speed = 1 }, "run");
            Spawn("runner", hx, hy + 24f, 5, 1f);
            yield return WaitFor(() => wg.ShockedDrawn > 0, 60f);
            Check("a monster stunned by lightning is drawn shocked", wg.ShockedDrawn > 0, "no shocked monster in 60 s");
            Debug.Log($"parade {scene}: shocked drawn {wg.ShockedDrawn}, short jolts among them {wg.JoltsDrawn}; loops audible: {string.Join(", ", SoundPlayer.Audible)}");
            int slot = -1; var en = Cur.Enemies;
            for (int i = 0; i < en.High; i++) if (en.Alive[i] && (en.Effects[i] & (byte)Hollowtide.Core.Effects.Shocked) != 0) { slot = i; break; }
            if (slot >= 0) yield return PhotoAround(ShotDir("shock"), "1-shocked-monster", WorldKit.ToWorld(en.X[slot], en.Y[slot], 1f), 5f);
            // shock-body-look: the body flickers (a level of the shared look), shakes, and after a full shock goes sooty, then back to normal
            if (slot >= 0)
            {
                var seen = new HashSet<int>();
                float until = Time.time + 1.5f;
                while (Time.time < until && slot < Cur.Enemies.High && Cur.Enemies.Alive[slot]) { seen.Add(WorldKit.ShockLevel(slot, Cur.Enemies.Effects[slot], WorldKit.IsJolt(Cur.Enemies.ShockItem[slot]), Time.time)); yield return null; }
                Check("a shocked body flickers between bright and dark", seen.Contains(WorldKit.ShockBright) && seen.Contains(WorldKit.ShockDark), $"levels seen {string.Join(", ", seen)}");
                yield return WaitFor(() => slot >= Cur.Enemies.High || !Cur.Enemies.Alive[slot] || (Cur.Enemies.Effects[slot] & (byte)Hollowtide.Core.Effects.Shocked) == 0, 10f);
                if (Cur.Enemies.Alive[slot])
                {
                    int level = WorldKit.ShockLevel(slot, Cur.Enemies.Effects[slot], false, Time.time);
                    Debug.Log($"parade {scene}: stun over, body level {level} ({(level >= WorldKit.ShockSoot ? "sooty" : "short jolt, no soot")})");
                    if (level >= WorldKit.ShockSoot)
                    {
                        yield return PhotoAround(ShotDir("shock"), "1b-soot-after-the-stun", WorldKit.ToWorld(Cur.Enemies.X[slot], Cur.Enemies.Y[slot], 1f), 5f);
                        float sootEnd = Time.time + 2.5f;
                        yield return WaitFor(() => Time.time > sootEnd - 1.0f && WorldKit.ShockLevel(slot, Cur.Enemies.Effects[slot], false, Time.time) == 0, 3f);
                        Check("the soot fades away", WorldKit.ShockLevel(slot, Cur.Enemies.Effects[slot], false, Time.time) == 0, "still sooty after its seconds");
                    }
                }
            }
            Send(new DebugKillAllEnemies(), "clear");
            yield return new WaitForSeconds(0.6f);
            Spawn("necromancer", hx, hy + 24f, 1, 1f);
            Spawn("skeleton_catapult", hx + 6f, hy + 24f, 1, 1f);
            // 26 Nov (FTT-250, third time: no zap in the pictures): the clock is stopped on the very frame the shot bursts, so the flash, the bolt
            // and the falling pieces are still there for the four pictures (the pause by speed came a few frames late, and the flash lives 0.16 s).
            WorldGame.ZapBurst = _ => Time.timeScale = 0f;
            yield return WaitFor(() => wg.ZapsDrawn > 0, 90f);
            Check("a thrown stone or meteor is zapped in the air and bursts", wg.ZapsDrawn > 0, "nothing zapped in 90 s");
            if (wg.ZapsDrawn > 0) yield return PhotoAround(ShotDir("shock"), "2-zapped-in-the-air", wg.LastZapAt, 8f);   // 26 Nov (FTT-250: the pictures caught no zap): aimed at where the burst was, not at a fixed spot
            WorldGame.ZapBurst = null; Time.timeScale = 1f;
            int zapRows = 0; foreach (var kv in SoundPlayer.RowsAsked) if (kv.Key.StartsWith("ShotZapped")) zapRows += kv.Value;
            Check("the zap asked for its ShotZapped sound row", zapRows > 0 || wg.ZapsDrawn == 0, $"rows asked: {string.Join(", ", SoundPlayer.RowsAsked.Keys)}");
        }
    }
}
