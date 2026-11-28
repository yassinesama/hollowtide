using System.Collections;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // The "storehouselook" proof scene, moved out of Parade.cs unchanged (27 Nov, FTT-392: one file per scene so workers stop queueing on one file).
    public sealed partial class Parade
    {
        internal static readonly bool Scene_storehouselook = Scene("storehouselook", "maps/test-flat-arena", "proof", "-", "-", p => p.StorehouseLookScene());

        // ---------- the storehouse shows its stock (26 Nov, card FTT-095) ----------
        // Three storehouses side by side, each filled through the rules' DebugFillStore (so the pile follows): wood at empty, half and full,
        // then stone and stone arrows half full, then the wood one filled and photographed at every step (wood, plank, stone, iron).
        // Checks: the pieces drawn grow with the stock, and a full store shows every place. The most is the snapshot's BuildingHopperMax.
        IEnumerator StorehouseLookScene()
        {
            // parade limit: 240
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
            IUiGame HudGame() => hud.Game;
            float hx = Mathf.Round(Cur.HearthX), hy = Mathf.Round(Cur.HearthY);
            var spots = new[] { new Vector2(hx + 9f, hy - 11f), new Vector2(hx + 15f, hy - 11f), new Vector2(hx + 21f, hy - 11f) };
            foreach (var sp in spots) Send(new PlaceBuilding { kind = "storehouse", pos = sp, byPlayer = true }, "storehouse");
            yield return WaitFor(() => { int n = 0; foreach (var b in HudGame().State.buildings) if (b.kind == "storehouse" && !b.rising) n++; return n == 3; }, 30f);
            var ids = new int[3];
            for (int i = 0; i < 3; i++) foreach (var b in HudGame().State.buildings) if (b.kind == "storehouse" && Vector2.Distance(b.pos, spots[i]) < 1.5f) ids[i] = b.id;
            Check("three storehouses stand", ids[0] != 0 && ids[1] != 0 && ids[2] != 0, $"ids {ids[0]}, {ids[1]}, {ids[2]}");
            if (ids[0] == 0 || ids[1] == 0 || ids[2] == 0) yield break;
            var rig = WorldGame.Current.Rig; rig.Locked = false;
            string dir = ShotDir("storehouselook");
            int MostOf(int id) { for (int i = 0; i < Cur.BuildingCount; i++) if (Cur.BuildingId[i] == id) return Cur.BuildingHopperMax[i]; return 0; }
            int Held(int id) { for (int i = 0; i < Cur.BuildingCount; i++) if (Cur.BuildingId[i] == id) return Cur.HopperN[i] > 0 ? Cur.HopperCount[i * RenderSnapshot.MaxHoppers] : 0; return 0; }
            IEnumerator Frames(int n) { FrameCap.Stir(); int from = Time.renderedFrameCount; yield return WaitFor(() => { FrameCap.Stir(); return Time.renderedFrameCount >= from + n; }, 5f); }
            IEnumerator Fill(int id, string item, int toCount)
            {
                int add = toCount - Held(id);
                if (add <= 0) yield break;
                string verdict = null;
                runner.Send(new Hollowtide.Game.DebugFillStore(id, item, add), (ok, reason) => verdict = ok ? "ok" : reason);
                yield return WaitFor(() => verdict != null, 5f);
                Check($"filled {item} to {toCount}", verdict == "ok", verdict ?? "no answer");
                // The snapshot holds it, then a frame is drawn after that (a paused, untouched game draws none: FrameCap.Stir wakes it).
                yield return WaitFor(() => { FrameCap.Stir(); return Held(id) == toCount; }, 5f);
                yield return Frames(2);
            }
            Vector3 At(int id) { foreach (var b in HudGame().State.buildings) if (b.id == id) return WorldKit.ToWorld(b.pos.x, b.pos.y) + Vector3.up * 1.2f; return Vector3.zero; }
            var wg = WorldGame.Current;
            int most = MostOf(ids[0]);
            Check("the snapshot gives the store's most", most > 0, $"BuildingHopperMax {most}");
            // wood: empty, half, full (the three sides' pictures each time)
            yield return Frames(3);
            int shownEmpty = wg.StockPiecesShown;
            yield return PhotoAround(dir, "1-wood-empty", At(ids[0]), 6f);
            yield return Fill(ids[0], "wood", most / 2);
            int shownHalf = wg.StockPiecesShown;
            yield return PhotoAround(dir, "2-wood-half", At(ids[0]), 6f);
            yield return Fill(ids[0], "wood", most);
            int shownFull = wg.StockPiecesShown;
            yield return PhotoAround(dir, "3-wood-full", At(ids[0]), 6f);
            Check("pieces grow with the stock", shownEmpty == 0 && shownHalf > shownEmpty && shownFull > shownHalf, $"empty {shownEmpty}, half {shownHalf}, full {shownFull}");
            // 26 Nov: StockPlacesTotal adds the places of ALL three stores (36 = 3 x 12), but only the first is full here, the other two
            // are empty until the stone fills below. The game was right (12 pieces = every place of the one full store); the check
            // compared one store with three. The three stand side by side, same kind and step, so one store has a third of the places.
            int placesOne = wg.StockPlacesTotal / 3;
            Check("a full store shows every place and its sign", placesOne > 0 && wg.StockPlacesTotal % 3 == 0 && shownFull == placesOne && wg.StockSignsShown == 1, $"full {shownFull} pieces of {placesOne} places in the one full store ({wg.StockPlacesTotal} over three), signs with a picture {wg.StockSignsShown}");
            // stone and stone arrows, half full
            yield return Fill(ids[1], "stone", MostOf(ids[1]) / 2);
            yield return Fill(ids[2], "stone_arrow", MostOf(ids[2]) / 2);
            yield return PhotoAround(dir, "4-stone-half", At(ids[1]), 6f);
            yield return PhotoAround(dir, "5-stone-arrow-half", At(ids[2]), 6f);
            Check("stone and arrows show pieces", wg.StockPiecesShown > shownFull, $"{wg.StockPiecesShown} pieces over three stores");
            // the wood one up every step, filled again at each
            int Tier() { foreach (var b in HudGame().State.buildings) if (b.id == ids[0]) return b.tier; return -1; }
            int LevelNow() { foreach (var b in HudGame().State.buildings) if (b.id == ids[0]) return TowerLevelPlan.Level(b.level, b.stone); return 0; }
            bool Rising() { foreach (var b in HudGame().State.buildings) if (b.id == ids[0]) return b.rising; return false; }
            foreach (var name in new[] { "6-step-plank", "7-step-stone", "8-step-iron" })
            {
                int tier0 = Tier(), level0 = LevelNow();
                Send(new UpgradeBuilding { id = ids[0] }, name);
                yield return WaitFor(() => Tier() != tier0 || LevelNow() != level0, 20f);
                yield return WaitFor(() => !Rising(), 20f);
                bool moved = Tier() != tier0 || LevelNow() != level0;
                Check("the storehouse goes up a step: " + name, moved, $"tier {tier0} to {Tier()}, level {level0} to {LevelNow()}");
                if (!moved) yield break;
                yield return Frames(3);
                int most2 = MostOf(ids[0]);
                Check("a step holds more", most2 > most, $"{most} to {most2}");
                most = most2;
                yield return Fill(ids[0], "wood", most);
                yield return PhotoAround(dir, name, At(ids[0]), 6f);
                            }
        }
    }
}
