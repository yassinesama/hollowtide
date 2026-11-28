using System.Collections;
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    public sealed partial class Parade
    {
        internal static readonly bool Scene_refinersteps = Scene("refinersteps", "maps/test-flat-arena", "-", "-", "-", p => p.RefinerStepsScene());

        // FTT-372 (his report 28 Nov: "upgrading the mason shows the old two lane model at Plank, Stone and Iron"): a mason, a sawmill, a forge and a combiner each taken through Plank, Stone and Iron
        // with the real button's order (UpgradeBuilding), a picture at each step, and a check that the model standing there is the row's own <oak file>_<step> one (mason_line_stone), never <kind>_stone.
        IEnumerator RefinerStepsScene()
        {
            // parade limit: 150
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            foreach (var it in new[] { "wood", "plank", "stone", "block", "iron" }) Send(new DebugGive { item = it, count = 9000 }, it);
            yield return new WaitForSeconds(0.5f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            var kinds = new[] { "mason", "sawmill", "forge", "combiner" };
            for (int k = 0; k < kinds.Length; k++)
                Send(new PlaceBuilding { kind = kinds[k], pos = new Vector2(hx - 9f + 6f * k, hy - 12f), rotation = 0, byPlayer = true }, kinds[k]);
            UiBuilding Find(string kind) { foreach (var b in hud.Game.State.buildings) if (b.kind == kind) return b; return null; }
            yield return WaitFor(() => { foreach (var kd in kinds) { var b = Find(kd); if (b == null || b.rising) return false; } return true; }, 30f);
            var rig = WorldGame.Current.Rig; rig.Locked = false;
            string dir = ShotDir("refinersteps");
            var steps = new[] { "", "_plank", "_stone", "_iron" };
            var names = new[] { "1-wood", "2-plank", "3-stone", "4-iron" };
            int bad = 0;
            foreach (var kind in kinds)
            {
                var b0 = Find(kind);
                if (b0 == null) { Check($"a {kind} stands", false, "not placed"); bad++; continue; }
                int id = b0.id;
                string oak = LookTable.S(LookTable.Building(kind), "oak") ?? kind;
                var at = WorldKit.ToWorld(b0.pos.x, b0.pos.y) + Vector3.up * 1.2f;
                for (int s = 0; s < steps.Length; s++)
                {
                    if (s > 0)
                    {
                        UiBuilding Now() { foreach (var b in hud.Game.State.buildings) if (b.id == id) return b; return null; }
                        int tier0 = Now().tier, level0 = TowerLevelPlan.Level(Now().level, Now().stone);
                        Send(new UpgradeBuilding { id = id }, kind + " " + names[s]);
                        yield return WaitFor(() => Now() != null && (Now().tier != tier0 || TowerLevelPlan.Level(Now().level, Now().stone) != level0), 20f);
                        yield return WaitFor(() => Now() != null && !Now().rising, 20f);
                        yield return new WaitForSeconds(0.5f);
                    }
                    string want = oak + steps[s];
                    var found = new List<string>();
                    var pos = WorldKit.ToWorld(b0.pos.x, b0.pos.y);
                    foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
                    {
                        string n = t.name.Replace("(Clone)", "").Trim();
                        if (!t.gameObject.activeInHierarchy || !n.StartsWith(kind) || (new Vector2(t.position.x - pos.x, t.position.z - pos.z)).magnitude > 2.5f) continue;
                        if (n == want || n == kind + steps[s] || n.Contains("_lanes")) found.Add(n);
                    }
                    bool ok = found.Contains(want) && !found.Exists(n => n != want);
                    if (!ok) bad++;
                    Check($"the {kind} at step {names[s]} stands as {want}", ok, $"models found there: {(found.Count == 0 ? "none" : string.Join(", ", found))}");
                    yield return PhotoAround(dir, kind + "-" + names[s], at, 7f);
                }
            }
            Check("every refiner step is its own line model", bad == 0, $"{bad} wrong steps");
        }
    }
}
