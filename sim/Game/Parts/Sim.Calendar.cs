using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>16 Nov, the abbey without end: the score at the run's end. Nights survived first; on a tie, more seconds held in the night lost, then more fire at the last dawn.</summary>
    public sealed class RunScore
    {
        public int NightsSurvived, FireHpAtLastDawn;
        public float SecondsInLastNight;
        public bool Won;
        /// <summary>21 Nov, the end screen: the enemy kind whose hit last hurt the fire; null on a win or when no enemy ever hurt it.</summary>
        [SaveAdded(20)] public string CauseKind;
        /// <summary>21 Nov: World.Stats at the end (enemies killed, buildings the player finished; walls, belts and junctions not counted).</summary>
        [SaveAdded(20)] public int EnemiesKilled, BuildingsBuilt;
        /// <summary>21 Nov: rules seconds from the first tick to the end.</summary>
        [SaveAdded(20)] public float SecondsPlayed;
    }

    public sealed partial class Sim
    {
        // ----- calendar and waves -----

        internal SeasonConfig Season => Content.Calendar.Seasons[seasonIndex];

        int PhaseTicks(Phase p)
        {
            var c = Content.Calendar;
            float sec = p == Phase.Day ? (World.Rules >= World.RulesDayByNight && c.DaySecondsBefore(day) is float byNight ? byNight : c.DaySeconds * Season.DayScale) : p == Phase.Dusk ? c.DuskSeconds : NightOf(day)?.MaxSeconds > 0 ? NightOf(day).MaxSeconds : c.NightSeconds * Season.NightScale;
            if (p == Phase.Night && World.Rules >= World.RulesNightClear && !Guided)   // 16 Nov, rules 19: the night lasts until cleared, the cap at most
                sec = NightOf(day)?.MaxSeconds > 0 ? Math.Min(NightOf(day).MaxSeconds, Content.NightCapSeconds) : Content.NightCapSeconds;
            return Math.Max(1, (int)Math.Round(sec * SimTime.TicksPerSecond));
        }

        void CalendarAfterStep()
        {
            // 19 Nov night (design, his words: "the night shouldn't start until they have things in place"): day 1 with an opening holds until its last step is done.
            dayHeld = opening && !tutFinished && phase == Phase.Day && tutorial.HoldsDay;   // 1 Dec: an opening with "holdsDay": false lets the day run
            if (dayHeld) return;
            // Regrowth runs in World once a second (each node's rate, times the season's RegrowMultiplier).
            phaseTicksLeft--;
            if (Map.DayOnly) { if (phaseTicksLeft <= 0) phaseTicksLeft = PhaseTicks(Phase.Day); return; } // the test bed's endless day
            bool nightCleared = phase == Phase.Night && World.PendingSpawns == 0 && WalkingEnemies() == 0 && phaseTicksLeft < PhaseTicks(Phase.Night) - SimTime.TicksPerSecond;
            if (phaseTicksLeft > 0 && !nightCleared) return;
            nightHeld = phase == Phase.Night && World.PhaseHeld();          // 10 Nov: dawn waits while a necromancer lives
            if (nightHeld) { phaseTicksLeft = 0; return; }
            nightCapped = phase == Phase.Night && !nightCleared && World.Rules >= World.RulesNightClear && !Guided;
            if (nightCapped) CapReport();

            switch (phase)
            {
                case Phase.Day:
                    SetPhase(Phase.Dusk);
                    ChooseRift();
                    if (gatheredNight == day) AnnounceRift(); // picked at dawn, told now as on any map
                    PreviewWaves();
                    break;
                case Phase.Dusk:
                    SetPhase(Phase.Night);
                    NightBegins();   // 16 Nov, night trials: the dusk kept for RetryNight, the night's counts begun
                    StartNight();
                    break;
                case Phase.Night:
                    EndNight();
                    break;
            }
        }

        /// <summary>The night whose dawn wins: the map's lastNight (16 Nov, the abbey), else the calendar's nights and any extra ones.</summary>
        internal int LastNight => Map.LastNight > 0 ? Map.LastNight : Content.Calendar.TotalNights + options.ExtraNights;

        /// <summary>Dawn: the run is won after the last night, otherwise the next day starts (and maybe the next season).</summary>
        internal int nightsSurvived;

        /// <summary>16 Nov: the tick the night under way began, the fire's hit points at the last dawn, and the run's score once it ends (null before).</summary>
        [SaveAdded(6)] internal int nightStartTick, fireHpAtLastDawn;
        [SaveAdded(6)] internal RunScore runScore;

        /// <summary>The night is past its time and a necromancer still lives, so dawn waits (State.Clock.NightHeld).</summary>
        internal bool nightHeld;

        void EndNight()
        {
            NightEnds(lost: false);
            nightHeld = false;
            nightsSurvived++;
            activeRift = -1;
            World.ClearSpawnJobs(); // the wave is over: whoever has not come out yet stays in the rift
            fireHpAtLastDawn = (int)Math.Ceiling(World.Goal.Hp);
            if (day >= LastNight && Map.Endless == null && !Map.NoWin) { End(Outcome.Won); return; }   // 16 Nov: "noWin", the score is the nights survived
            day++;
            // 18 Nov: a sleeping rift wakes at the dawn of its first night (RiftWoke: Id the rift, Kind the side its monsters come in by, Pos the rift).
            for (int i = 0; i < rifts.Count; i++)
                if (rifts[i].Open && rifts[i].OpensNight == day && day > 1)
                    events.Add((int)EventType.RiftWoke, rifts[i].Id, RiftSide(i), day, 0, rifts[i].Pos);
            int perSeason = Math.Max(1, Content.Calendar.NightsPerSeason);
            int newSeason = Map.Endless != null
                ? ((day - 1) / perSeason) % Content.Calendar.Seasons.Count                 // endless: the seasons keep turning
                : Math.Min(Content.Calendar.Seasons.Count - 1, (day - 1) / perSeason);
            if (newSeason != seasonIndex)
            {
                seasonIndex = newSeason;
                ApplySeason(silent: false);
            }
            // 15 Nov, level 12: of the night's leftovers on the dead soil, ShelterPerRift a rift wait there for dusk; the rest burn like any in daylight.
            World.MoonTonight = Forms.Night;
            if (World.Rules >= World.RulesGroups && World.Rules < World.RulesMoons && Map.DeadSoil.Count > 0 && Map.Endless == null)   // 17: nobody burns at dawn, so nobody shelters
            {
                var at = new List<Vec2>();   // a local: a field would be saved state
                foreach (var r in rifts) at.Add(r.Pos);
                World.ShelterAtDawn(at, Content.ShelterPerRift, events);
            }
            SetPhase(Phase.Day);
            ScheduleDayWave();   // 16 Nov, rules 19: the day's own waves
        }

        void SetPhase(Phase p)
        {
            phase = p;
            // The Hollow cannot stand sunlight: from dawn, every one still walking burns away within seconds.
            World.Daylight = p == Phase.Day && Map.Endless == null; World.GarrisonCall = p == Phase.Day ? World.GarrisonIn : p == Phase.Dusk ? World.GarrisonStroll : World.GarrisonFight;   // FTT-323: in by day, out at dusk, fight at night
            World.WorkSlow = p == Phase.Night && World.Rules >= World.RulesNightWork ? Math.Max(1f, Content.Tables.NightWorkSlow) : 1f;   // rules 101
            phaseTicksLeft = PhaseTicks(p);
            events.Add((int)EventType.PhaseChanged, 0, (int)p, day, 0, Map.Hearthfire);
            if (p == Phase.Dusk) TellBossesAtDusk();   // rules 75: "<boss> is coming"
            else if (p == Phase.Day) bossTonight = -1;
            // 19 Nov, rules 56 (the full moon nights): at dusk the coming night's moon is told, for the howl and the big moon.
            if (p == Phase.Dusk && World.Rules >= World.RulesMoonRise)
            {
                int night = ComingNight() > 0 ? ComingNight() : day;
                byte moon = Map.MoonOf(night);
                if (moon == Forms.FullMoon || moon == Forms.BloodMoon)
                {
                    events.Add((int)EventType.FullMoonRose, 0, moon, night, 0, Map.Hearthfire);
                    bool blood = moon == Forms.BloodMoon && World.Rules >= World.RulesBloodAdvice && Content.AdviceBloodMoon != null;   // rules 77: the blood moon's own row
                    AdviseRow(blood ? Content.AdviceBloodMoon : Content.AdviceFullMoon, Map.Hearthfire, -1);   // rules 57: content's full_moon advice
                }
            }
        }

        void ApplySeason(bool silent)
        {
            World.LakesFrozen = Season.LakesFrozen;
            World.UnitSpeedScale = Season.UnitSpeedScale;
            World.BeltSpeedScale = Season.BeltSpeedScale * BeltTechScale;
            World.RegrowMultiplier = Season.RegrowMultiplier * TreeRegrowScale;
            if (!silent) events.Add((int)EventType.SeasonChanged, 0, seasonIndex, day, 0, Map.Hearthfire);
        }

        void StartNight()
        {
            nightStartTick = TickCount;
            World.MoonTonight = Map.MoonOf(day);   // 16 Nov: a full or blood moon night
            if (Map.Endless != null) return; // the endless map has no nightly waves
            if (World.Rules >= World.RulesGroups) World.Releasing = true;   // level 12: the ones sheltered at dawn march first
            if (gatheredNight == day) { ReleaseGathered(); return; } // it came out by day and leaves on its schedule
            SpawnWave(Content.PortalSpawnSeconds, gather: false);
        }
    }
}
