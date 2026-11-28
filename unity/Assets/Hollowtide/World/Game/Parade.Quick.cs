using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "quick" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_quick = Scene("quick", "maps/test-flat-arena", "proof", "-", "-", p => p.QuickScene());

        // A second run in the same app (13 Nov night: the world's landing lights were destroyed with the first run and every frame of
        // his night 6 threw in the draw; no check ever started a second run). A landing flash in the first run, Play again, then
        // flashes and a few seconds of drawing in the second: the scene's "no exceptions" check fails on any draw step that throws.
        // The smoke runs it (mac_smoke.py), so no build with a step throwing after a restart is handed over.
        // 18 Nov (Yassine: two tiers of proof; QUICK is the default for every pass): well under a minute, only that the app he opens
        // is sound. It starts and the map loads (the app is launched on maps/abbey from his content folder), the bar opens, every bar
        // row has its icon and model and every projectile its own look (table lookups, no waiting), then the game runs three game
        // minutes fast forward (Advance, no frames waited) with no fault and no stop. The pictured scenes are FULL only.
        IEnumerator QuickScene()
        {
            float started = Time.realtimeSinceStartup;
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            Check("the map loads and ticks", Cur != null && Cur.Tick > 5 && Cur.BuildingCount > 0, $"map {runner.MapName}, tick {(Cur != null ? Cur.Tick : -1)}, buildings {(Cur != null ? Cur.BuildingCount : -1)}");
            if (hud == null) { Check("the screen is up", false, "no HollowtideUI"); yield break; }
            // 18 Nov (Yassine: arrows heard landing, never fired): every missile a tower can shoot (the sim's projectile names: the arrow
            // tower's, the volley tower's, the ballista's, each ammo's) has a firing sound row, its own or its base kind's.
            {
                var player = Object.FindFirstObjectByType<SoundPlayer>();
                var silent = new List<string>(); var heard = new List<string>();
                if (player != null) foreach (var pn in runner.Sim.ProjectileNames) { var row = player.FiredRow(pn); if (row == null) silent.Add(pn); else heard.Add(pn + ": " + row); }
                Check("every tower missile plays a firing sound", player != null && silent.Count == 0, player == null ? "no sound player" : $"silent: {(silent.Count == 0 ? "none" : string.Join(", ", silent))}; {string.Join(", ", heard)}");
            }
            // The bar: the Towers group opens.
            var bar = typeof(HollowtideUI).GetField("bar", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)?.GetValue(hud) as BuildBar;
            // The bar fills its slots once the catalog has loaded: pressed again every half second, up to 10 s.
            for (float barFrom = Time.realtimeSinceStartup; bar != null && !bar.ListOpen && Time.realtimeSinceStartup - barFrom < 10f; )
            {
                bar.PressGroup("Towers");
                for (int f = 0; f < 30 && !bar.ListOpen; f++) yield return null;
            }
            Check("the bar opens", bar != null && bar.ListOpen, bar == null ? "no bar" : $"list open {bar.ListOpen}");
            if (bar != null && bar.ListOpen) bar.PressGroup("Towers");
            // Table lookups: every bar row of this run has its icon and its model (missing art listed, a model not used failed).
            var bad = new List<string>(); var listed = new List<string>();
            var wg = WorldGame.Current;
            foreach (var r in hud.Catalog.rows)
            {
                if (!hud.Catalog.InRun(r) || r.group == "Tools") continue;
                if (Resources.Load<Sprite>("Icons/Buildings/" + r.kind) == null) bad.Add("icon ? " + r.kind);
                bool drawnElsewhere = r.costIsPerMetre || r.contentKind == "belt" || r.contentKind == "wall" || WallRenderer.IsGate(r.kind);
                bool hasModel = r.contentKind == "trap" ? ArtTable.Model(r.kind) != null : wg != null && wg.Buildings.HasModel(r.kind);
                if (!drawnElsewhere && !hasModel) { if (ArtTable.Model(r.kind) != null) bad.Add("its model not used " + r.kind); else listed.Add("no model yet " + r.kind); }
            }
            // 23 Nov (the red archer's boneArrow, a shot the rules make up with no look row, drawn as a white ball since 8 Nov): a shot
            // drawn as the plain ball fails; other stand-ins are listed.
            foreach (var k in WorldGame.StandIns) (k.StartsWith("projectile ") ? bad : listed).Add(k);
            Check("every bar row has its icon and model", bad.Count == 0, (bad.Count == 0 ? "ok" : string.Join(", ", bad)) + (listed.Count > 0 ? "; listed, not failed: " + string.Join(", ", listed) : ""));
            // 18 Nov (Yassine on the 00:36 build: a level 1 tower's card goes straight to iron): a fresh arrow tower's own card, its
            // upgrade button's real text read off the screen (SelectionPanel), at each level: stone, then iron, then no button.
            {
                // ui's one card (18 Nov, ThingCard inside StatsCard): every word showing on it, joined; the reinforce row reads
                // "Reinforce to stone" or "Reinforce to iron", nothing when the tower is at the top.
                string CardText()
                {
                    var any = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance;
                    foreach (var f in typeof(HollowtideUI).GetFields(any))
                    {
                        if (!(f.GetValue(hud) is StatsCard sc) || sc.Card == null || !sc.Card.Open) continue;
                        var root = typeof(ThingCard).GetField("root", any)?.GetValue(sc.Card) as RectTransform;
                        if (root == null) continue;
                        var words = new List<string>();
                        foreach (var t in root.GetComponentsInChildren<UnityEngine.UI.Text>(false)) if (!string.IsNullOrEmpty(t.text)) words.Add(t.text);
                        return string.Join(" | ", words);
                    }
                    return "no card";
                }
                IEnumerator Ticks(int n) { bool d = false; runner.SetSpeed(0); runner.Advance(n, () => d = true); while (!d) yield return null; for (int f = 0; f < 5; f++) yield return null; }
                Send(new DebugBuildRadius { tiles = 40f }, "radius");
                foreach (var it in new[] { "wood", "block", "plank", "iron" }) Send(new DebugGive { item = it, count = 500 }, it);
                Vector2 spot = default; bool found = false;
                foreach (var (dx, dy) in new[] { (-9f, -6f), (9f, -6f), (-9f, 6f), (9f, 6f), (0f, -10f), (-13f, 0f), (13f, 0f), (0f, 11f) })
                {
                    var at = new Vector2(Mathf.Round(Cur.HearthX + dx), Mathf.Round(Cur.HearthY + dy));
                    string answer = null; var ask = new PlaceBuilding { kind = "arrow_tower", pos = at, byPlayer = true };
                    for (int f = 0; f < 60 && answer == null; f++) { if (ui.TryCheck(ask, out var r) && (r.ok || !string.IsNullOrEmpty(r.reason))) answer = r.ok ? "ok" : r.reason; yield return null; }
                    if (answer == "ok") { spot = at; found = true; break; }
                }
                int tower = 0; string c1 = "-", c1Locked = "-", c2 = "-", c3 = "-";
                if (found)
                {
                    Send(new PlaceBuilding { kind = "arrow_tower", pos = spot, byPlayer = true }, "arrow tower");
                    yield return Ticks(20 * 15);   // built
                    foreach (var bb in hud.Game.State.buildings) if (bb.kind == "arrow_tower" && Vector2.Distance(bb.pos, spot) < 1.5f) tower = bb.id;
                    if (tower != 0)
                    {
                        hud.Select(tower);
                        for (int f = 0; f < 10; f++) yield return null;
                        // 19 Nov (design: one ladder, content's "tiers" with UpgradeTower; the old stone and iron Reinforce is gone from the
                        // arrow tower): every tier content lists is climbed in order, each one a step, and no Reinforce offered.
                        UiBuilding T() { foreach (var bb in hud.Game.State.buildings) if (bb.id == tower) return bb; return null; }
                        foreach (var it in new[] { "wood", "plank", "block", "iron" }) Send(new DebugGive { item = it, count = 500 }, it);
                        yield return Ticks(2);
                        c1 = CardText();
                        int max = T()?.tierMax ?? -1, start = T()?.tier ?? -1; var steps = new List<int>();
                        for (int k = 0; k < max && T() != null && T().tier < max; k++)
                        {
                            // 17:02 run: a Send with a callback never answered here; the game's own check says why, then the
                            // scene's usual Send (as the old Reinforce steps did).
                            string upWhy = null; var upAsk = new UpgradeBuilding { id = tower };
                            for (int f = 0; f < 60 && upWhy == null; f++) { if (ui.TryCheck(upAsk, out var r) && (r.ok || !string.IsNullOrEmpty(r.reason))) upWhy = r.ok ? "ok" : r.reason; yield return null; }
                            if (upWhy != "ok") c3 = "refused " + (upWhy ?? "no answer from the check");
                            Send(upAsk, "tier up");
                            // 18:46 run: quick plays paused, so waiting on the clock never let the sim take the command; ticks it on, as the
                            // old Reinforce steps did.
                            yield return Ticks(20);
                            for (int f = 0; f < 10; f++) yield return null;
                            steps.Add(T() != null && T().tier == start + k + 1 ? T().tier : -1);   // -1: this step did not take
                        }
                        string refused = c3; c3 = CardText();
                        c2 = $"tiers {start} of {max}, climbed to {string.Join(", ", steps)}" + (refused != null && refused.StartsWith("refused") ? " (" + refused + ")" : "");
                        hud.Select(0);
                    }
                }
                bool reinforce = c1.IndexOf("Reinforce to", System.StringComparison.OrdinalIgnoreCase) >= 0 || c3.IndexOf("Reinforce to", System.StringComparison.OrdinalIgnoreCase) >= 0;
                bool climbed = tower != 0 && !c2.Contains("-1") && !c2.StartsWith("-");
                Check("a fresh arrow tower climbs content's tiers one by one, no Reinforce offered", tower != 0 && climbed && !reinforce,
                      $"spot {(found ? spot.ToString() : "none")}, tower {tower}; {c2}; Reinforce offered {reinforce}");
            }

            // 18 Nov (Yassine: paused with Space, the belts still moved): paused through the same button, nothing the game draws moves
            // for 30 frames: the game's drawing clock stands, the belt stripes stand, and every belt item's drawn place stands.
            {
                var beltsR = Object.FindFirstObjectByType<BeltRenderer>();
                ui.Send(new SetSpeed { speed = 1 }, _ => { });
                for (int f = 0; f < 10; f++) yield return null;
                ui.Send(new SetSpeed { speed = 0 }, _ => { });
                for (int f = 0; f < 5; f++) yield return null;
                float clock0 = WorldKit.GameTime, stripe0 = beltsR != null ? beltsR.StripePhase : 0f;
                var items0 = new List<Vector2>(); for (int i = 0; i < Cur.BeltItemCount; i++) items0.Add(new Vector2(Cur.ItemX[i], Cur.ItemY[i]));
                for (int f = 0; f < 30; f++) yield return null;
                int moved = 0; for (int i = 0; i < Mathf.Min(items0.Count, Cur.BeltItemCount); i++) if (Vector2.Distance(items0[i], new Vector2(Cur.ItemX[i], Cur.ItemY[i])) > 1e-4f) moved++;
                bool still = WorldKit.GameTime == clock0 && (beltsR == null || beltsR.StripePhase == stripe0) && moved == 0;
                Check("paused, nothing drawn moves", still, $"clock {clock0:F2} then {WorldKit.GameTime:F2}, stripes {(beltsR != null ? $"{stripe0:F3} then {beltsR.StripePhase:F3}" : "no belts")}, {items0.Count} belt items, {moved} moved");
            }

            // Three game minutes fast forward: no fault, no stop.
            int faults0 = SimRunner.FaultCount, t0 = runner.TicksDone;
            runner.SetSpeed(0);
            bool done = false;
            runner.Advance(20 * 180, () => done = true);
            float asked = Time.realtimeSinceStartup;
            while (!done && Time.realtimeSinceStartup - asked < 30f) yield return null;
            for (int f = 0; f < 3; f++) yield return null;   // the faults reach the main thread
            Check("three game minutes run with no fault", done && runner.TicksDone - t0 >= 3600 && SimRunner.FaultCount == faults0 && !runner.Stopped,
                  $"ticks {runner.TicksDone - t0} in {Time.realtimeSinceStartup - asked:F1} s, faults {SimRunner.FaultCount - faults0}{(SimRunner.Last != null ? " (" + SimRunner.Last.What + ")" : "")}, stopped {runner.Stopped}");
            Debug.Log($"parade {scene}: {Time.realtimeSinceStartup - started:F1} s in the scene");
        }
    }
}
