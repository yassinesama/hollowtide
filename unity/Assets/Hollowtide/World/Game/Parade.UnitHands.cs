using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "units" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_units = Scene("units", "maps/test-flat-arena", "-", "-", "300", p => p.UnitHands());

        IEnumerator UnitHands()
        {
            var unitNames = new[] { "archer", "knight", "pyromancer" };
            for (int i = 0; i < unitNames.Length; i++) Send(new DebugSpawnUnit { kind = unitNames[i], pos = new Vector2(-6f + i * 6f, -6f), count = 1 }, "unit " + unitNames[i]);
            yield return new WaitForSeconds(2f);
            UnitHandsNow("standing", false);
            // Fighting (the ninth run judged the clip name a bad signal): the sim's own unit state says when a unit attacks
            // (Hollowtide.Core.UnitState.Attacking); at that moment the screen must play its attack and hold its set. A husk beside each unit, 20 s.
            for (int i = 0; i < unitNames.Length; i++) Spawn("husk", -6f + i * 6f, -3f, 1, 1f);
            // The knight is melee: the archer and the pyromancer shot its husk dead before it got there (tenth run). Two shield
            // husks (200 health each) right at it, so it has something to swing at.
            Spawn("shield_husk", 0f, -4.5f, 2, 1f);   // the knight stands at (0, -6)
            fought.Clear(); attackSince.Clear();
            for (float t = 0f; t < 20f && fought.Count < unitNames.Length; t += Time.deltaTime) { UnitHandsNow("fighting", true); yield return null; }
            foreach (var n in unitNames) if (!fought.Contains(n)) Check($"hand {n} fighting", false, "the sim never put it in its attack state within 20 s");
            // Burning (13 Nov): a unit set burning by the sim (DebugBurnUnit, sim c317db1; a dragon's breath missed them twice), and
            // flames must show on it while the sim says it burns.
            int burnId = 0; var bu = Cur.Units;
            for (int s = 0; s < bu.High && burnId == 0; s++) if (bu.Alive[s]) burnId = SimIds.Unit(s, bu.Generation[s]);
            runner.Ask(() => runner.Sim is RealSim real ? real.DebugBurnUnit(burnId, 6f) : "no sim", r => { if (!"ok".Equals(r)) Debug.Log($"parade {scene} burn: {r}"); });
            bool burning = false, flames = false;
            for (float t = 0f; t < 5f && !flames; t += Time.deltaTime)
            {
                var uu = Cur.Units; burning = false;
                for (int s = 0; s < uu.High; s++) if (uu.Alive[s] && (uu.Effects[s] & 1) != 0) burning = true;
                yield return null;
                if (burning && UnitLook.BurningShown > 0) flames = true;
            }
            Check("burning unit flames", flames, flames ? $"{UnitLook.BurningShown} burning units drawn with flames" : burning ? $"the sim says a unit burns, no flames drawn (hidden by fog {UnitLook.BurningHidden}, no marks {UnitLook.BurningNoMarks}, no body box {UnitLook.BurningNoBox})" : "no unit burning within 5 s of DebugBurnUnit");
        }

        void UnitHandsNow(string state, bool attacking)
        {
            var looks = WorldGame.Current.Units; var u = Cur.Units;
            var seen = new HashSet<int>();
            for (int s = 0; s < u.High; s++)
            {
                if (!u.Alive[s]) continue;
                var unit = looks.At(s);
                if (unit == null || !seen.Add(unit.Kind)) continue;
                if (attacking && (fought.Contains(unit.Name) || u.State[s] != UnitLook.Attacking)) { if (attacking && u.State[s] != UnitLook.Attacking) attackSince.Remove(unit.Name); continue; }
                // Read 0.15 s into the attack state, so the draw has had its frames whichever runs first.
                if (attacking) { if (!attackSince.TryGetValue(unit.Name, out var since)) { attackSince[unit.Name] = Time.time; continue; } if (Time.time - since < 0.15f) continue; }
                var held = new SortedSet<string>(Held(unit.Model));
                var want = new SortedSet<string>(UnitWants(unit.Name));
                if (attacking)
                {
                    fought.Add(unit.Name);
                    // One frame after the sim says attack, the screen plays an attack (the archer: shoot, reload, aim, or "" right
                    // at a shot), never idle or walk.
                    bool attackClip = unit.Playing != Clips.Idle && unit.Playing != Clips.WalkA;
                    Check($"attack {unit.Name} fighting", attackClip, $"sim state attack, screen plays {(unit.Playing == "" ? "a shot" : unit.Playing)}");
                }
                Check($"hand {unit.Name} {state}", held.SetEquals(want), $"clip {unit.Playing}, holds {(held.Count == 0 ? "nothing" : string.Join(", ", held))}, wants {string.Join(", ", want)}");
            }
            if (!attacking && seen.Count == 0) Check("hand units " + state, false, "no unit is drawn");
        }
    }
}
