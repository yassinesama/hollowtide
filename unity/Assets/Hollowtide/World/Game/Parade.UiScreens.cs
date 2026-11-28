using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "uiscreens" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_uiscreens = Scene("uiscreens", "maps/abbey", "proof", "front", "240", p => p.UiScreensScene());

        // 18 Nov (the ember tree, the book, the advice quests): the tree screen open, the book on the rift ox's page with its portrait
        // playing, and the advice line as the sim fires it (or, after 40 s of no advice, the bridge's own ShowAdvice, said so). Pictured.
        IEnumerator UiScreensScene()
        {
            string dir = System.IO.Path.Combine(Application.dataPath, Application.isEditor ? "../Logs/uiscreens" : "../../../../Logs/uiscreens");
            System.IO.Directory.CreateDirectory(dir);
            foreach (var f in System.IO.Directory.GetFiles(dir, "*.png")) System.IO.File.Delete(f);
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            var hud = Object.FindFirstObjectByType<HollowtideUI>();
            if (hud == null) { Check("the screen is up", false, "no HollowtideUI"); yield break; }
            var flags = System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance;
            IEnumerator Picture(string file) { Photo(System.IO.Path.Combine(dir, file)); yield return new WaitForEndOfFrame(); yield return null; }
            // 1. The tree.
            hud.OpenTech();
            for (int f = 0; f < 15; f++) yield return null;
            yield return Picture("1-ember-tree.png");
            var tech = typeof(HollowtideUI).GetField("tech", flags)?.GetValue(hud);
            tech?.GetType().GetMethod("Hide")?.Invoke(tech, null);
            for (int f = 0; f < 5; f++) yield return null;
            // 2. The book on the rift ox, its portrait turning.
            var book = typeof(HollowtideUI).GetField("book", flags)?.GetValue(hud) as BookPage;
            bool bookShown = false; Texture portrait = null;
            if (book != null)
            {
                book.Show();
                typeof(BookPage).GetMethod("ShowEnemy", flags)?.Invoke(book, new object[] { "rift_ox" });
                for (int f = 0; f < 60; f++) yield return null;
                bookShown = book.Open;
                portrait = UiPortrait.Of?.Invoke("rift_ox");
                yield return Picture("2-book-rift-ox.png");
                book.Hide();
            }
            Check("the book shows a monster page with its portrait", bookShown && portrait != null && ui.Catalog.bookEnemies.ContainsKey("rift_ox"),
                  $"book open {bookShown}, portrait {(portrait != null ? portrait.width + " px" : "none")}, {ui.Catalog.bookEnemies.Count} monster pages");
            // 3. The advice line: the first one the sim fires (early_camps comes early), else shown by hand.
            runner.SetSpeed(3);
            for (float t0 = Time.time; ui.State.advice == null && Time.time - t0 < 40f; ) yield return null;
            bool fired = ui.State.advice != null;
            if (!fired) ui.ShowAdvice("first_ox", "south", Cur.Tick, new Vector2(Cur.HearthX, Cur.HearthY - 20f));
            for (int f = 0; f < 15; f++) yield return null;
            yield return Picture("3-advice-line.png");
            // ui's polish round (0829e64e, a25c752b): the sawmill selected while it cooks, and the bottom bar with a tool held over a tile.
            {
                // ui c9013206: the bar's cost chip with an arrow tower held before any gift, the pile maybe short (have and need per item).
                hud.PickTool("arrow_tower");
                var camT = Camera.main;
                if (camT != null) { var sp0 = camT.WorldToScreenPoint(WorldKit.ToWorld(Cur.HearthX + 6f, Cur.HearthY - 6f)); hud.ScriptedInput = new UiInput { mouse = new Vector2(sp0.x, sp0.y) }; }
                for (int f = 0; f < 20; f++) yield return null;
                yield return Picture("polish-5-bar-tower-held.png");
                hud.ScriptedInput = null; hud.Placement.Cancel();
                Send(new DebugBuildRadius { tiles = 40f }, "radius");
                Send(new DebugGive { item = "wood", count = 600 }, "wood");
                var spot = new Vector2(Mathf.Round(Cur.HearthX + 8f) + 0.5f, Mathf.Round(Cur.HearthY - 7f) + 0.5f);
                ui.Send(new PlaceBuilding { kind = "sawmill", pos = spot, byPlayer = true }, _ => { });
                yield return new WaitForSeconds(5f);
                Send(new DebugFillHoppers(), "fill");
                yield return new WaitForSeconds(3f);
                int saw = 0; foreach (var b in ui.State.buildings) if (b.kind == "sawmill") saw = b.id;
                var rigU = Camera.main != null ? Camera.main.GetComponent<CameraRig>() : null;
                if (rigU != null) { rigU.Locked = false; rigU.Jump(WorldKit.ToWorld(spot.x, spot.y), 16f); }
                if (saw != 0) hud.Select(saw);
                yield return new WaitForSecondsRealtime(1.5f);   // ui e359e8f5: the card's numbers arrive about a second after the click
                yield return Picture("polish-1-sawmill-after.png");
                hud.Select(0);
                hud.PickTool("lumber_camp");
                var camU = Camera.main;
                if (camU != null) { var sp = camU.WorldToScreenPoint(WorldKit.ToWorld(spot.x - 4f, spot.y - 2f)); hud.ScriptedInput = new UiInput { mouse = new Vector2(sp.x, sp.y) }; }
                for (int f = 0; f < 20; f++) yield return null;
                yield return Picture("polish-1-bar-after.png");
                hud.ScriptedInput = null;
                Check("ui polish shots taken", saw != 0, $"sawmill {saw}");
                // 18 Nov (ui fb049c90): the same sawmill running, fed wood by a belt from an unloader beside a storehouse (the base line's
                // layout, unloader 3 m above its store), routed by the sim into the sawmill, and its card pictured once wood has arrived.
                if (saw != 0)
                {
                    Vector2? storeAt = null, unAt = null;
                    // 20 Nov: the store and the unloader cost planks since the prices by material (19 Nov: 80 wood and 20 planks, 20 wood
                    // and 5 planks). The scene gave wood only, every store spot was refused for planks, and the check failed on "no unloader".
                    Send(new DebugGive { item = "plank", count = 200 }, "planks for the store and the unloader");
                    // A storehouse is 4 tiles, an unloader 2: both stand on whole metres (the .5 spots were snapped and blocked, 22:06 run), the
                    // unloader's middle 3 m from the store's, touching it; and only once the store is built (it must be working).
                    yield return host.StartCoroutine(PlaceFirst("storehouse", Around(new Vector2(Mathf.Round(spot.x + 10f), Mathf.Round(spot.y + 8f)), 4f, 3), v => storeAt = v));
                    yield return new WaitForSeconds(6f);
                    // The unloader beside its store: above, below, then either side.
                    if (storeAt.HasValue) { var st0 = storeAt.Value; yield return host.StartCoroutine(PlaceFirst("unloader", new[] { st0 + new Vector2(0f, 3f), st0 + new Vector2(0f, -3f), st0 + new Vector2(-3f, 0f), st0 + new Vector2(3f, 0f), st0 + new Vector2(1f, 3f), st0 + new Vector2(-1f, -3f), st0 + new Vector2(-3f, 1f), st0 + new Vector2(3f, -1f) }, v => unAt = v)); }
                    yield return new WaitForSeconds(4f);
                    var unPos = unAt ?? Vector2.zero;
                    int arrived = 0;
                    void IntoSaw(int id, string item, Vector3 at) { if (id == saw) arrived++; }
                    FeelHooks.BeltItemArrived += IntoSaw;
                    string laidS = null; int unS = 0;
                    yield return host.StartCoroutine(AskSim(sim =>
                    {
                        unS = BuildingAt(sim, unPos.x, unPos.y);
                        if (unS == 0) return "no unloader";
                        var r = sim.RouteBelt(unS, saw);
                        if (!r.Ok) return "no route: " + r.Reason;
                        var apply = sim.Apply(new Hollowtide.Game.PlaceBelt(new List<Hollowtide.Core.Vec2>(r.Points)) { PressedOn = unS, ReleasedOn = saw });
                        return apply.Ok ? "laid" : "refused " + apply.Reason;
                    }, a2 => laidS = a2));
                    if (unS != 0) Send(new SetUnloaderItem { id = unS, item = "wood" }, "unloader wood");
                    runner.SetSpeed(3);
                    for (float t0 = Time.time; arrived < 4 && Time.time - t0 < 40f; ) yield return null;
                    yield return new WaitForSeconds(4f);
                    runner.SetSpeed(1);
                    if (rigU != null) rigU.Jump(WorldKit.ToWorld(spot.x + 3f, spot.y + 1f), 18f);
                    hud.Select(saw);
                    yield return new WaitForSecondsRealtime(1.5f);
                    yield return Picture("polish-1-sawmill-running.png");
                    // ui b92fbefd: the unloader feeding it, wood picked, on the one card (Gives, Pick G).
                    if (unS != 0)
                    {
                        hud.Select(unS);
                        yield return new WaitForSecondsRealtime(1.5f);
                        yield return Picture("polish-3-unloader-card.png");
                    }
                    hud.Select(0);
                    FeelHooks.BeltItemArrived -= IntoSaw;
                    Check("a sawmill fed by a belt, pictured running", laidS == "laid" && arrived > 0, $"belt {laidS ?? "no answer"}, {arrived} wood arrived in the sawmill");
                }
                // ui e791b9f0: an arrow tower on the same docked card, the pile short of its stone level's price (no stone given), so the
                // red have and need and "Missing N ..." show.
                {
                    Vector2? towerAt = null;
                    yield return host.StartCoroutine(PlaceFirst("arrow_tower", Around(new Vector2(spot.x - 6f, spot.y), 2f, 3), v => towerAt = v));
                    yield return new WaitForSeconds(6f);
                    int tower = 0; float bestT = float.MaxValue;
                    if (towerAt.HasValue) foreach (var b in ui.State.buildings) if (b.kind == "arrow_tower") { float d = (b.pos - towerAt.Value).sqrMagnitude; if (d < bestT) { bestT = d; tower = b.id; } }
                    if (tower != 0)
                    {
                        if (rigU != null) rigU.Jump(WorldKit.ToWorld(towerAt.Value.x, towerAt.Value.y), 16f);
                        hud.Placement.Cancel();   // the bar shot's lumber camp was still in hand (21:47 run)
                        hud.Select(tower);
                        yield return new WaitForSecondsRealtime(1.5f);
                        yield return Picture("polish-2-tower-card.png");
                        // 20 Nov (screens cd559df5, the tower-card review): the Upgrade button's hover, each number now, the gain, the result.
                        if (hud.CardUpgradeOnScreen is Vector2 upAt)
                        {
                            hud.HoverCardUpgrade(true);
                            for (int f = 0; f < 10; f++) { hud.ScriptedInput = new UiInput { mouse = upAt, overUi = true }; yield return null; }
                            yield return Picture("polish-2b-tower-upgrade-hover.png");
                            hud.ScriptedInput = null; hud.HoverCardUpgrade(false);
                        }
                        Debug.Log($"parade {scene}: the tower card's upgrade hover: {(hud.CardUpgradeOnScreen.HasValue ? "shown" : "no Upgrade button")}");
                        hud.Select(0);
                    }
                    Check("an arrow tower's card pictured", tower != 0, $"tower {tower} at {(towerAt.HasValue ? towerAt.Value.ToString() : "refused everywhere")}");
                }
                // ui 5a7aabe9 (design, for Yassine): the Hearthfire on the one card, the pile short of its next level (no stone given), 1.5 s
                // after the click.
                {
                    int hearthB = 0; foreach (var b in ui.State.buildings) if (b.kind == "hearthfire") { hearthB = b.id; break; }
                    if (hearthB != 0)
                    {
                        if (rigU != null) rigU.Jump(WorldKit.ToWorld(Cur.HearthX, Cur.HearthY), 22f);
                        hud.Select(hearthB);
                        yield return new WaitForSecondsRealtime(1.5f);
                        yield return Picture("polish-4-base-card.png");
                        hud.Select(0);
                    }
                    Check("the base's card pictured", hearthB != 0, $"hearthfire {hearthB}");
                }
                // ui's barracks card: one placed beside the camp spot, selected, 1.5 s after the click.
                {
                    Send(new DebugSetCoreLevel { level = 3 }, "level 3");   // the barracks opens at base level 3 (22:06 run: locked_3)
                    yield return new WaitForSeconds(1f);
                    Vector2? barAt = null;
                    yield return host.StartCoroutine(PlaceFirst("barracks", Around(new Vector2(spot.x - 6f, spot.y + 8f), 3f, 3), v => barAt = v));
                    yield return new WaitForSeconds(6f);
                    int bar = 0; float bestB = float.MaxValue;
                    if (barAt.HasValue) foreach (var b in ui.State.buildings) if (b.kind == "barracks") { float d = (b.pos - barAt.Value).sqrMagnitude; if (d < bestB) { bestB = d; bar = b.id; } }
                    if (bar != 0)
                    {
                        if (rigU != null) rigU.Jump(WorldKit.ToWorld(barAt.Value.x, barAt.Value.y), 16f);
                        hud.Select(bar);
                        yield return new WaitForSecondsRealtime(1.5f);
                        yield return Picture("polish-6-barracks-card.png");
                        hud.Select(0);
                    }
                    Debug.Log($"parade {scene}: barracks card {(bar != 0 ? "pictured" : "no barracks placed")}");
                }
            }
            Check("an advice line shows", ui.State.advice != null, fired ? $"fired by the sim: {ui.State.advice.id}, side {ui.State.advice.side ?? "none"}: {ui.State.advice.line}" : "no advice fired in 40 s at 3x; shown by hand (first_ox, south)");
        }
    }
}
