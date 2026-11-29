using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>A spawn point of the Hollow.</summary>
    public sealed class Rift
    {
        public int Id;
        public string Name;
        public Vec2 Pos;
        public bool Open = true;
        /// <summary>16 Nov, the abbey: the first night it sends (the map's rifts[].opensNight); before it, it stays shut. 0: from the start.</summary>
        [SaveAdded(4)] public int OpensNight;
        /// <summary>Shown to the player: always, since FTT-365 retired the fog.</summary>
        public bool Known = true;
        /// <summary>The guard enemy that closes the rift when killed, or 0 (none in the content yet).</summary>
        public int WardenId;
        /// <summary>An outpost sees it, so its next wave is shown at dusk.</summary>
        public bool Visible;
        /// <summary>Tonight's wave from this rift, only filled while Visible (enemy kind, count).</summary>
        public readonly List<WaveEntry> NextWave = new List<WaveEntry>();
    }

    public sealed partial class Sim
    {
        /// <summary>The rift that sends tonight's wave on a oneRiftPerNight map, picked at dusk; -1 when every open rift sends (other maps, boss nights, by day).</summary>
        internal int activeRift = -1;
        int lastRift = -1, lastRiftRun;

        /// <summary>Does this rift send tonight: open, and the chosen one when one is chosen.</summary>
        internal bool RiftSends(int i) => Live(i) && (activeRift < 0 || activeRift == i);

        /// <summary>How many rifts send on this night (at least 1): tonight's pick on a oneRiftPerNight map, every live one on a later night.</summary>
        int SendingOn(int night)
        {
            int open = 0;
            for (int i = 0; i < rifts.Count; i++) if (night == day ? RiftSends(i) : Live(i, night)) open++;
            return Math.Max(1, open);
        }

        /// <summary>Open, and its first night has come (16 Nov, rifts[].opensNight): night n's rifts, n being tonight by day and dusk.</summary>
        internal bool Live(int i, int night = -1) => rifts[i].Open && (night < 0 ? day : night) >= rifts[i].OpensNight;

        /// <summary>18 Nov (Yassine: the west rift sleeps until the first winter is over): a rift asleep until its first night (the map's rifts[].opensNight).</summary>
        public bool Dormant(int i) => i >= 0 && i < rifts.Count && rifts[i].Open && day < rifts[i].OpensNight;

        /// <summary>
        /// Dusk on a oneRiftPerNight map with two open rifts or more: one sends tonight, picked by the seeded roll among the open ones, but not the one
        /// that sent the last two nights. A boss night opens them all. RiftChosen tells the screen either way (Id -1: every rift).
        /// </summary>
        void ChooseRift(bool announce = true)
        {
            if (gatheredNight == day) return; // picked at dawn, when the wave started gathering on its dead soil
            activeRift = -1;
            if (!Waves.OneRiftPerNight || Map.Endless != null) return;
            int open = 0;
            for (int i = 0; i < rifts.Count; i++) if (Live(i)) open++;
            if (open < 2) return;
            WaveFor(day, waveScratch, out int boss, out _);
            if (boss >= 0) { if (announce) AnnounceRift(); return; }
            int choices = 0;
            for (int i = 0; i < rifts.Count; i++) if (Live(i) && !(i == lastRift && lastRiftRun >= 2)) choices++;
            int pick = Math.Min(choices - 1, (int)(World.Rng.Range(0f, 1f) * choices));
            for (int i = 0; i < rifts.Count; i++)
            {
                if (!Live(i) || (i == lastRift && lastRiftRun >= 2)) continue;
                if (pick-- == 0) { activeRift = i; break; }
            }
            lastRiftRun = activeRift == lastRift ? lastRiftRun + 1 : 1;
            lastRift = activeRift;
            if (announce) AnnounceRift();
        }

        /// <summary>RiftChosen for tonight's pick on a oneRiftPerNight map with two open rifts or more (Id -1: every rift, a boss night).</summary>
        void AnnounceRift()
        {
            if (!Waves.OneRiftPerNight || Map.Endless != null) return;
            int open = 0;
            for (int i = 0; i < rifts.Count; i++) if (Live(i)) open++;
            if (open < 2) return;
            events.Add((int)EventType.RiftChosen, activeRift, 0, day, 0, activeRift >= 0 ? rifts[activeRift].Pos : Map.Hearthfire);
        }

        internal bool OutpostSees(Vec2 p) => OutpostWithin(p, Content.OutpostSeesRiftWithin);

        /// <summary>A standing, finished outpost within r of p.</summary>
        internal bool OutpostWithin(Vec2 p, float r)
        {
            if (Content.OutpostKind < 0) return false;
            var b = World.Buildings;
            float r2 = r * r;
            for (int s = 0; s < b.High; s++)
                if (b.IsAlive(s) && !b.items[s].Wrecked && !b.items[s].Rising && b.items[s].Kind == Content.OutpostKind && Vec2.DistSq(b.items[s].Pos, p) <= r2) return true;
            return false;
        }

        /// <summary>The way a rift's portal faces: straight at the core.</summary>
        internal Vec2 RiftFacing(int rift) => (Map.Hearthfire - rifts[rift].Pos).Normalized;

        const float WardenInFront = 1.6f; // clear of the portal's plane

        /// <summary>One guard (the enemy kind marked guardsRift in content) sits on each rift. Killing it closes that rift for good.</summary>
        void SpawnWardens()
        {
            int k = Content.RiftGuardKind;
            if (k < 0) return;
            for (int i = 0; i < rifts.Count; i++)
                rifts[i].WardenId = World.SpawnEnemy(k, rifts[i].Pos + RiftFacing(i) * WardenInFront, i + 1);
        }

        void OnEnemyDied(int id, int kind, int tag)
        {
            for (int ri = 0; ri < rifts.Count; ri++)
                if (rifts[ri].Open && rifts[ri].WardenId == id) CloseRift(ri);
        }

        /// <summary>
        /// Shuts a rift for good: no more waves from it, its unfinished wave stays inside, RiftClosed. Every rift shut wins (not on an endless map).
        /// Since 10 Nov content has no warden, so nothing in play closes a rift; the rule stays for a map or a mode that wants it.
        /// </summary>
        internal void CloseRift(int ri)
        {
            {
                var r = rifts[ri];
                if (!r.Open) return;
                r.Open = false;
                World.RoadEnds.Remove(r.Pos);
                r.Visible = false;
                r.NextWave.Clear();
                World.ClearSpawnJobs(ri + 1); // the rest of tonight's wave from it never comes
                events.Add((int)EventType.RiftClosed, r.Id, 0, 0, 0, r.Pos);
                bool allClosed = true;
                foreach (var o in rifts) if (o.Open) allClosed = false;
                if (allClosed && Map.Endless == null) End(Outcome.Won);
            }
        }
    }
}
