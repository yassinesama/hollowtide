using System.Collections;
using System.Collections.Generic;
using Hollowtide.Bridge;
using Hollowtide.UI;
using UnityEngine;

namespace Hollowtide.World
{
    // FTT-315 (27 Nov, his "automated fishing, and the hero can fish too; the machine moves at the rhythm at which it produces"): the two proof
    // scenes of the fishing. Both run on the abbey, whose one pond lies north east of the fire. The dips are counted against the rules' own produced events.
    public sealed partial class Parade
    {
        internal static readonly bool Scene_fishingdip = Scene("fishingdip", "maps/abbey", "proof", "-", "330", p => p.FishingDipScene());  // 27 Nov (FTT-315): ten fish from a fishing machine on the abbey pond, the rod dips once for each
        internal static readonly bool Scene_herofishing = Scene("herofishing", "maps/abbey", "proof", "-", "200", p => p.HeroFishingScene());  // 27 Nov (FTT-315): the hero gathers fish at the pond and carries them

        // The pond of the map (its node id and place); false when the map has none.
        bool PondOf(out int id, out Vector2 at)
        {
            id = 0; at = default;
            for (int i = 0; i < Cur.NodeCount; i++) if (Cur.NodeKind[i] == "pond") { id = Cur.NodeId[i]; at = new Vector2(Cur.NodeX[i], Cur.NodeY[i]); return true; }
            return false;
        }

        // Level 2 fire (the fishing machine needs it), what a fishing machine and a storehouse cost, day, no waves.
        IEnumerator FishingPrepare()
        {
            yield return WaitFor(() => Cur != null && Cur.Tick > 5 && WorldGame.Current != null, 30f);
            Send(new DebugFireImmortal { on = true }, "fire immortal");
            Send(new DebugWaveMultiplier { multiplier = 0f }, "no waves");
            Send(new DebugSetPhase { phase = "Day" }, "day");
            Send(new DebugRevealAll { on = true }, "reveal");
            Send(new DebugBuildRadius { tiles = 40f }, "radius");
            Send(new DebugSetCoreLevel { level = 3 }, "level 3");
            GrantPriceOf("fishery", "storehouse");
            foreach (var it in new[] { "wood", "plank", "stone", "block" }) Send(new DebugGive { item = it, count = 800 }, it);
            yield return new WaitForSeconds(0.5f);
        }

        // One fishing machine on the pond with a belt south to a storehouse; 10 fish. The rod must dip once for each fish the rules make, each fish
        // leaves the hook onto the belt without a jump, and the rod is seen up and down from four sides.
        IEnumerator FishingDipScene()
        {
            string dir = ShotDir("fishingdip");
            yield return FishingPrepare();
            if (!PondOf(out _, out var pond)) { Check("the map has a pond", false, "no pond node"); yield break; }
            int id = -1; Vector2 at = default;
            yield return StandBuilding("fishery", pond, 0, (i, p) => { id = i; at = p; });
            Check("the fishing machine stands on the pond", id >= 0, $"id {id}");
            if (id < 0) yield break;
            int store = -1; Vector2 sat = default;
            yield return StandBuilding("storehouse", at + new Vector2(0f, -9f), 0, (i, p) => { store = i; sat = p; });
            if (store >= 0)
            {
                var from = OutsideEdge(at, 2); var to = OutsideEdge(sat, 0); to.x = from.x;
                Send(new PlaceBelt { points = new List<Vector2> { RealSim.SnapTile(from), RealSim.SnapTile(to) } }, "fish belt");
            }
            var home = WorldKit.ToWorld(at.x, at.y, 1.2f);
            WatchFrom(home);
            int made = 0;
            System.Action<int, string, Vector3> count = (b, item, p) => { if (b == id) made++; };
            FeelHooks.BuildingProduced += count;
            int dipsBefore = MakerPass.DipsStarted, caughtBefore = MakerPass.FishCaught;
            MakerPass.StepWatch(at, 4f);
            Send(new SetSpeed { speed = 2 }, "faster");
            yield return WaitFor(() => made >= 1 && MakerPass.TapNow < 0.02f, 40f);
            Time.timeScale = 0f;
            yield return PhotoAround(dir, "1-rod-up", home, 7f);
            WatchFrom(home);
            Time.timeScale = 1f;
            yield return WaitFor(() => MakerPass.TapNow > 0.97f, 40f);
            Time.timeScale = 0f;
            yield return PhotoAround(dir, "2-rod-down", home, 7f);
            WatchFrom(home);
            Time.timeScale = 1f;
            yield return WaitFor(() => made >= 10, 200f);
            yield return new WaitForSeconds(2f);
            FeelHooks.BuildingProduced -= count;
            int dips = MakerPass.DipsStarted - dipsBefore, caught = MakerPass.FishCaught - caughtBefore;
            Check("over 10 fish the rod dips 10 times, counted from the game's own events", made >= 10 && dips == made, $"{made} fish made, {dips} dips");
            Check("each fish is drawn once on the hook", caught == made, $"{caught} fish on the hook, {made} made");
            Check("no fish or belt piece jumps between frames (under a quarter tile)", MakerPass.StepJumps == 0, $"{MakerPass.StepJumps} jumps, largest step {MakerPass.StepMax:0.00} m {MakerPass.StepWhere}");
            Send(new SetSpeed { speed = 1 }, "normal speed");
            // a fish on the belt: wait for the next one the rules make, a second and a half after it, with the clock stopped there
            int next = made + 1;
            FeelHooks.BuildingProduced += count;
            yield return WaitFor(() => made >= next, 30f);
            FeelHooks.BuildingProduced -= count;
            yield return new WaitForSeconds(1.5f);
            Time.timeScale = 0f;
            yield return PhotoAround(dir, "3-fish-on-belt", WorldKit.ToWorld(at.x + 0.5f, at.y - 3.5f, 0.4f), 5f);
            Time.timeScale = 1f;
        }

        // The hero walks to the pond, gathers fish with his gather clip and carries them (on his back, as every load).
        IEnumerator HeroFishingScene()
        {
            string dir = ShotDir("herofishing");
            yield return FishingPrepare();
            if (!PondOf(out int node, out var pond)) { Check("the map has a pond", false, "no pond node"); yield break; }
            var hero = WorldGame.Current.Hero;
            Send(new HeroGather { nodeId = node }, "gather fish");
            yield return WaitFor(() => hero != null && hero.Playing == Clips.Chop1H, 90f);
            Check("the hero gathers at the pond with his gather clip", hero != null && hero.Playing == Clips.Chop1H, $"clip {(hero != null ? hero.Playing.ToString() : "none")}");
            yield return HeroAround(dir, "1-fishing", hero);
            yield return WaitFor(() => Cur.HeroStackCountA + Cur.HeroStackCountB > 0, 90f);
            Check("he carries the fish", Cur.HeroStackCountA + Cur.HeroStackCountB > 0, $"stack {Cur.HeroStackCountA} + {Cur.HeroStackCountB}");
            yield return HeroAround(dir, "2-carrying", hero);
        }
    }
}
