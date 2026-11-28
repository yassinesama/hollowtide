using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "shots" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_shots = Scene("shots", "maps/test-cliff-ramp", "-", "-", "-", p => p.Shots());

        IEnumerator Shots()
        {
            Send(new DebugRevealAll { on = true }, "reveal");
            WorldGame.LookAt = new Vector2(10f, -1f); WorldGame.LookDistance = 16f;
            Send(new HeroMove { pos = new Vector2(10f, -4f) }, "hero to the foot");
            yield return WaitFor(() => Mathf.Abs(Cur.HeroY + 4f) < 1f && Mathf.Abs(Cur.HeroX - 10f) < 1f, 25f);
            Send(new DebugSpawnUnit { kind = "archer", pos = new Vector2(16f, 3f), count = 1 }, "archer on top");
            Spawn("bone_archer", 10f, 2f, 3, 1f);
            Spawn("husk", 16f, -4f, 1, 1f);
            var launches = new List<Flight>();
            System.Action<int, bool, Vector3, Vector3, float> launch = (source, has, tip, pos, done) => launches.Add(new Flight { Source = source, Muzzle = has, Tip = tip, First = pos, Done = done });
            // Each shot's last drawn point, and whether it sat inside some enemy's body (plus 1 m) on that frame. Seventh run: the hero
            // shot the husk beside him and the unit the bone archers beside it, not the targets the scene had in mind; a shot is right
            // when it ends in what it was shot at, whichever enemy that is.
            var lasts = new Dictionary<(int, Vector2), (Vector3 pos, float t, bool inBody)>();
            System.Action<int, Vector2, Vector3, float> drawn = (source, start, pos, t) =>
            {
                if (lasts.TryGetValue((source, start), out var l) && t <= l.t) return;
                lasts[(source, start)] = (pos, t, InSomeEnemy(pos));
            };
            ProjectileRenderer.Launched += launch;
            ProjectileRenderer.Drawn += drawn;
            Bounds? heroBox = null, huskBox = null; var archerBoxes = new List<Bounds>();
            float end = Time.time + 12f;
            while (Time.time < end)
            {
                yield return null;
                heroBox = BodyPicks.Hero?.Invoke() ?? heroBox;
                int h = FirstOf("husk"); if (h >= 0) huskBox = BodyPicks.EnemyBox(h) ?? huskBox;
                int a = FirstOf("bone_archer"); if (a >= 0 && BodyPicks.EnemyBox(a).HasValue) archerBoxes.Add(BodyPicks.EnemyBox(a).Value);
            }
            ProjectileRenderer.Launched -= launch;
            ProjectileRenderer.Drawn -= drawn;
            int heroId = Cur.HeroId;
            int upAt = 0, upN = 0, downAt = 0, downN = 0; string upWhy = "", downWhy = "";
            foreach (var f in launches)
            {
                bool fromHero = f.Source == heroId, fromUnit = SimIds.IsUnit(f.Source) && f.Source != heroId;
                if (!fromHero && !fromUnit) continue;
                float off = f.Muzzle ? Vector3.Distance(f.First, f.Tip) : 99f;
                bool ok = f.Muzzle && off <= f.Done + 0.3f;
                string why = f.Muzzle ? $" (first drawn {off:F2} m from the tip after {f.Done:F2} m flown)" : " (no weapon point found)";
                if (fromHero) { upN++; if (ok) upAt++; else if (upWhy.Length == 0) upWhy = why; }
                else { downN++; if (ok) downAt++; else if (downWhy.Length == 0) downWhy = why; }
            }
            int upEnd = 0, upSeen = 0, downEnd = 0, downSeen = 0; string upEndWhy = "", downEndWhy = "";
            foreach (var kv in lasts)
            {
                if (kv.Value.t < 0.75f) continue;
                bool fromHero = kv.Key.Item1 == heroId;
                if (!fromHero && !SimIds.IsUnit(kv.Key.Item1)) continue;
                string why = $" (last seen {kv.Value.pos} at {kv.Value.t:F2} of its flight, in no enemy body)";
                if (fromHero) { upSeen++; if (kv.Value.inBody) upEnd++; else if (upEndWhy.Length == 0) upEndWhy = why; }
                else { downSeen++; if (kv.Value.inBody) downEnd++; else if (downEndWhy.Length == 0) downEndWhy = why; }
            }
            Check("shot up from the weapon", upN > 0 && upAt == upN, $"{upAt} of {upN} hero shots leave his crossbow tip{upWhy}");
            Check("shot down from the weapon", downN > 0 && downAt == downN, $"{downAt} of {downN} archer unit shots leave its crossbow tip{downWhy}");
            Check("hero shot ends in an enemy", upSeen > 0 && upEnd == upSeen, $"{upEnd} of {upSeen} hero shots seen ending inside an enemy body{upEndWhy}");
            Check("unit shot ends in an enemy", downSeen > 0 && downEnd == downSeen, $"{downEnd} of {downSeen} unit shots seen ending inside an enemy body{downEndWhy}");
        }

        // Inside the body box (plus 1 m) of any live enemy on this frame.
        bool InSomeEnemy(Vector3 p)
        {
            var e = Cur.Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.Alive[s]) continue;
                var box = BodyPicks.EnemyBox(s);
                if (!box.HasValue) continue;
                var b = box.Value; b.Expand(1f);
                if (b.Contains(p)) return true;
            }
            return false;
        }
    }
}
