using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 19 Nov night (design, his words: "the night shouldn't start until they have things in place"; "there is the timer of the day, don't have
    // that for the very first one"): a map with "opening": "<guided game id>" plays that game's steps over the plain game. The plain game runs as
    // ever (waves, day rows, advice, the calendar), nothing is gated, and day 1 holds (no clock) until the opening's last step is done; then the
    // day runs out and dusk comes. The steps show in the TutorialView as a guided game's do (GameId the opening's id); a step may propose spots.
    public sealed partial class Sim
    {
        /// <summary>This game plays an opening over the plain game (the tutorial plan is the opening's steps).</summary>
        [SaveAdded(26)] internal bool opening;
        /// <summary>Day 1 is held by the opening now: no clock (Clock.DayHeld).</summary>
        [SaveAdded(26)] internal bool dayHeld;
        /// <summary>1 Dec: the opening has jumped to its night step (TutorialPlan.NightStep), once.</summary>
        [SaveAdded(56)] internal bool openingNightJumped;

        /// <summary>A guided game (the tutorial's own rules: gates, dawns, no waves of the map); false for the plain game and an opening.</summary>
        internal bool Guided => tutorial != null && !opening;

        void OpeningFromMap(MapData map, GameContent content, SimOptions options)
        {
            if (options.Tutorial || tutorial != null) return;
            if (!(map.Raw?["opening"] is Newtonsoft.Json.Linq.JValue v) || !(v.Value is string id)) return;
            int g = content.Guided.FindIndex(x => x.Id == id);
            if (g < 0) throw new ContentException($"the map's opening {id}: tutorial.json has no game of that id");
            tutorial = content.Guided[g];
            tutGame = g;
            opening = true;
        }

        /// <summary>1 Dec (his words: "Long before the night comes. So please don't mention this until the real night comes"): the day's
        /// steps are done and the next is the night's own: it waits, off screen, until the first night falls.</summary>
        internal bool WaitsForNight => opening && !openingNightJumped && tutorial.NightStep != null && TutStep?.Id == tutorial.NightStep && phase != Phase.Night;

        /// <summary>The opening's steps, one tick: the guided machinery without its nights, dawns or pile floor.</summary>
        void OpeningStep()
        {
            if (tutFinished) return;
            if (phase == Phase.Night && !openingNightJumped && tutorial.NightStep != null)
            {
                // 1 Dec: night fell while the day's steps ran: the night's step now, whatever step he was on.
                openingNightJumped = true;
                int at = tutorial.Steps.FindIndex(x => x.Id == tutorial.NightStep);
                if (at > tutStep) { JumpToStep(at); spotsAt = -1; }
            }
            if (WaitsForNight) return;   // 1 Dec: the night's step waits off screen for the real night
            if (phase == Phase.Night) tutNightSeen = true;   // 1 Dec: the night step's "nightOver" passes at the dawn after it, as in a guided game
            var step = TutStep;
            if (step == null) { FinishTutorial(); dayHeld = false; return; }
            if (tutDoneTicks > 0)
            {
                if (--tutDoneTicks == 0) { NextOpeningStep(); }
                return;
            }
            tutStallTicks++;
            CountForStep(step);
            bool passed = Passed(step);
            if (tutLooks++ == 0 && passed && step.Trigger != "buttonPressed")
            {
                tutMetAtStart = true;
                events.Add((int)EventType.TutorialStepMetAtStart, tutStep, 0, 0, 0, Map.Hearthfire);
            }
            if (passed) tutDoneTicks = Math.Max(1, (int)((step.DoneSeconds >= 0 ? step.DoneSeconds : tutorial.DoneSeconds) * SimTime.TicksPerSecond));
        }

        void NextOpeningStep()
        {
            tutSay = TutStep?.ThenText;
            tutStep++; tutHanded = 0; tutStallTicks = 0; tutButton = false; tutCounted = 0; tutSelected = false;
            tutToggled = tutRecalled = tutCalled = tutReleased = false; tutFocus = null; tutLooks = 0; tutMetAtStart = false; tutAmmoAtStart?.Clear();
            spotsAt = -1;
            if (TutStep == null) { FinishTutorial(); dayHeld = false; }
        }

        // ----- spots: up to three good places for a kind a step names ("spots": "lumber_camp") -----

        [NotSaved] List<Vec2> spots;
        [NotSaved] int spotsAt = -1;
        const int SpotsEveryTicks = 40;

        /// <summary>
        /// Up to 3 places a building of this kind may go now, best first: accepted by the game's own check with no warning (for a camp: in
        /// reach of trees no other camp takes), off the monsters' road (2 tiles clear), nearest the fire (or the step's spotsNear place), at least 6 m apart.
        /// </summary>
        internal IReadOnlyList<Vec2> SpotsFor(string kind) => SpotsFor(kind, Map.Hearthfire);

        internal IReadOnlyList<Vec2> SpotsFor(string kind, Vec2 near)
        {
            spots ??= new List<Vec2>(3);
            if (kind == null) { spots.Clear(); return spots; }
            if (spotsAt >= 0 && World.Tick - spotsAt < SpotsEveryTicks) return spots;
            spotsAt = World.Tick;
            spots.Clear();
            int k = Content.Tables.FindBuilding(kind);
            if (k < 0) return spots;
            float size = Content.Tables.Buildings[k].Size;
            var cands = new List<(Vec2 at, float d)>();
            var fire = Map.Hearthfire;
            for (int r = 4; r <= 40; r += 2)
                for (int a = 0; a < 24; a++)
                {
                    float ang = a * (float)Math.PI * 2f / 24f;
                    var at = SnapBuilding(fire + new Vec2(DetMath.Cos(ang) * r, DetMath.Sin(ang) * r), size);
                    var c = Check(new PlaceBuilding(kind, at, 0));
                    if (!c.Ok || c.Warning != null || (c.Needed > 0 && c.InReach < c.Needed)) continue;
                    if (OnRoad(at, size * 0.5f + 2f)) continue;
                    cands.Add((at, Vec2.Dist(at, near)));
                }
            NodeSpots(kind, k, size, near, cands); cands.Sort((x, y) => x.d.CompareTo(y.d));   // FTT-371: a gatherer on its node is offered its nodes
            foreach (var (at, _) in cands)
            {
                bool far = true;
                foreach (var s in spots) if (Vec2.Dist(s, at) < 6f) { far = false; break; }
                if (far) spots.Add(at);
                if (spots.Count == 3) break;
            }
            return spots;
        }

        bool OnRoad(Vec2 at, float clear)
        {
            foreach (var road in State.EnemyRoad)
                foreach (var p in road.Points)
                    if (Vec2.Dist(p, at) <= clear) return true;
            return false;
        }
    }
}
