#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    /// <summary>One thing on the clock: a frame rising, a thing coming down, or (rules 101) a repair mending at night. World.Sites lists them, oldest first.</summary>
    public struct Site
    {
        public int Id;
        /// <summary>Its building or wall kind, a tree's item, -1 for a belt tile or a fork.</summary>
        public int Kind;
        public Vec2 Pos;
        /// <summary>Coming down; otherwise a frame rising.</summary>
        public bool Down;
        /// <summary>A bridge tile. Its events carry Other 1.</summary>
        public bool Bridge;
        public int TicksLeft, Ticks;
        public float Progress => Ticks > 0 ? 1f - (float)TicksLeft / Ticks : 1f;
        /// <summary>A frame: the hit points it gains when it has risen. Coming down: it was a ruin when asked.</summary>
        internal float Give;
        internal bool Ruin;
        /// <summary>22 Nov, rules 101: a repair at night: Give hit points come back a little every tick until its time is up (World.Mend).</summary>
        public bool Mend;
    }

    // Things take time to go up and come down. A frame is the thing itself with Rising set and a tenth of its hit points: it blocks like
    // the finished thing and does nothing else. A thing coming down works on until its time is up, then goes with its refund.
    public sealed partial class World
    {
        const float FrameHpShare = 0.1f;

        Site[] sites = new Site[64];
        int siteCount;
        readonly Dictionary<int, int> siteAt = new Dictionary<int, int>(64);

        public ReadOnlySpan<Site> Sites => new ReadOnlySpan<Site>(sites, 0, siteCount);

        /// <summary>Rising or coming down.</summary>
        public bool OnSite(int id) => siteAt.ContainsKey(id);
        public bool Rising(int id) => siteAt.TryGetValue(id, out int i) && !sites[i].Down && !sites[i].Mend;
        public bool ComingDown(int id) => siteAt.TryGetValue(id, out int i) && sites[i].Down;

        /// <summary>0 to 1 for a frame; 1 for anything else.</summary>
        public float BuildProgress(int id) => siteAt.TryGetValue(id, out int i) && !sites[i].Down && !sites[i].Mend ? sites[i].Progress : 1f;

        /// <summary>0 to 1 for a thing coming down; 0 for anything else.</summary>
        public float TakeDownProgress(int id) => siteAt.TryGetValue(id, out int i) && sites[i].Down ? sites[i].Progress : 0f;

        /// <summary>Seconds this thing's frame takes to rise.</summary>
        public float BuildSecondsOf(int id)
        {
            switch (Ids.Kind(id))
            {
                case Ids.KindBuilding: return Buildings.TryResolve(id, out int b) ? Tables.Buildings[Buildings.items[b].Kind].BuildSeconds : 0;
                case Ids.KindBelt: return ElevatorSeconds(id) ?? (IsBridge(id) ? Tables.Belt.BridgeBuildSeconds : Tables.Belt.BuildSeconds);
                case Ids.KindSplitter: return Tables.Belt.SplitterBuildSeconds;
                case Ids.KindWall: return Walls.TryResolve(id, out int w) ? Tables.Walls[Walls.items[w].Kind].BuildSeconds : 0;
                default: return 0;
            }
        }

        /// <summary>This id is a bridge tile.</summary>
        public bool IsBridge(int id) => Ids.Kind(id) == Ids.KindBelt && BeltPieces.TryResolve(id, out int p) && BeltPieces.items[p].Bridge;

        /// <summary>The piece Take down reaches on this one's tile: the bridge over a crossed belt, otherwise the piece itself.</summary>
        public int TopPiece(int id)
        {
            if (Ids.Kind(id) != Ids.KindBelt || !BeltPieces.TryResolve(id, out int p)) return id;
            int up = bridgeAt[BeltPieces.items[p].Cell] - 1;
            return up >= 0 ? BeltPieces.items[up].Id : id;
        }

        /// <summary>Where it stands, a wall's middle for a wall. False when it is gone.</summary>
        public bool PlaceOf(int id, out Vec2 pos)
        {
            pos = default;
            switch (Ids.Kind(id))
            {
                case Ids.KindBuilding: if (!Buildings.TryResolve(id, out int b)) return false; pos = Buildings.items[b].Pos; return true;
                case Ids.KindBelt: if (!BeltPieces.TryResolve(id, out int p)) return false; pos = BeltPieces.items[p].Pos; return true;
                case Ids.KindSplitter: if (!Splitters.TryResolve(id, out int f)) return false; pos = Splitters.items[f].Pos; return true;
                case Ids.KindWall: if (!Walls.TryResolve(id, out int w)) return false; pos = (Walls.items[w].From + Walls.items[w].To) * 0.5f; return true;
                case Ids.KindStatic: if (!Nodes.TryResolve(id, out int n)) return false; pos = Nodes.items[n].Pos; return true;
                case Ids.KindTrap: if (!Traps.TryResolve(id, out int t)) return false; pos = Traps.items[t].Mid; return true;   // FTT-453: so a far trap refuses like a far wall
                default: return false;
            }
        }

        int SiteKind(int id)
        {
            switch (Ids.Kind(id))
            {
                case Ids.KindBuilding: return Buildings.TryResolve(id, out int b) ? Buildings.items[b].Kind : -1;
                case Ids.KindWall: return Walls.TryResolve(id, out int w) ? Walls.items[w].Kind : -1;
                case Ids.KindStatic: return Nodes.TryResolve(id, out int n) ? Nodes.items[n].Item : -1;
                default: return -1;
            }
        }

        static int ToTicks(float seconds) => Math.Max(1, (int)Math.Round(seconds * SimTime.TicksPerSecond));

        void AddSite(in Site site)
        {
            if (siteCount == sites.Length) Array.Resize(ref sites, sites.Length * 2);
            siteAt[site.Id] = siteCount;
            sites[siteCount++] = site;
        }

        /// <summary>The thing just placed starts as a frame, unless its kind takes no time. Things placed at load never call this: they stand finished.</summary>
        public void StartFrame(int id, EventBuffer events)
        {
            float seconds = BuildSecondsOf(id);
            if (seconds <= 0) { CountBuilt(id); return; }
            AddFrame(id, seconds, false, events);
        }

        /// <summary>A frame of this many seconds; rebuilt: a ruin put back (not counted as a new building when it has risen).</summary>
        void AddFrame(int id, float seconds, bool rebuilt, EventBuffer events)
        {
            if (!PlaceOf(id, out var pos)) return;
            int ticks = ToTicks(seconds), kind = SiteKind(id);
            bool bridge = IsBridge(id);
            AddSite(new Site { Id = id, Kind = kind, Pos = pos, Bridge = bridge, TicksLeft = ticks, Ticks = ticks, Give = MakeFrame(id), Ruin = rebuilt });
            events.Add(CoreEvents.BuildStarted, id, kind, bridge ? 1 : 0, seconds, pos);
        }

        /// <summary>
        /// 22 Nov, rules 101 (Yassine: "repair or rebuild during the day should be same but during the night 10 to 15 times slower"): a ruin
        /// just put back (Rebuild) rises as a frame over its build time times WorkSlow when that is above 1; otherwise it stands at once.
        /// </summary>
        public void RebuildRising(int id, EventBuffer events)
        {
            float seconds = BuildSecondsOf(id) * WorkSlow;
            if (WorkSlow > 1f && seconds > 0) AddFrame(id, seconds, true, events);
        }

        /// <summary>
        /// 22 Nov, rules 101: amount hit points of repair on this thing, paid for. Whole at once while WorkSlow is 1; above, the health comes
        /// back a little every tick over its build time times WorkSlow times the share of its health that was missing (a Mend site).
        /// </summary>
        public void Mend(int id, float amount)
        {
            float max = MaxHpOf(id);
            float seconds = BuildSecondsOf(id) * WorkSlow * (max > 0 ? Math.Min(1f, amount / max) : 0f);
            if (WorkSlow <= 1f || seconds <= 0 || !PlaceOf(id, out var pos)) { AddHp(id, amount); return; }
            int ticks = ToTicks(seconds);
            AddSite(new Site { Id = id, Kind = SiteKind(id), Pos = pos, TicksLeft = ticks, Ticks = ticks, Give = amount, Mend = true });
        }

        float MaxHpOf(int id)
        {
            switch (Ids.Kind(id))
            {
                case Ids.KindBuilding: return Buildings.TryResolve(id, out int b) ? Buildings.items[b].MaxHp : 0;
                case Ids.KindWall: return Walls.TryResolve(id, out int w) ? Walls.items[w].MaxHp : 0;
                default: return 0;
            }
        }

        /// <summary>Hit points back on a building or wall piece, never above its whole.</summary>
        void AddHp(int id, float amount)
        {
            switch (Ids.Kind(id))
            {
                case Ids.KindBuilding: if (Buildings.TryResolve(id, out int b)) { ref Building bb = ref Buildings.items[b]; bb.Hp = Math.Min(bb.MaxHp, bb.Hp + amount); } break;
                case Ids.KindWall: if (Walls.TryResolve(id, out int w)) { ref Wall ww = ref Walls.items[w]; ww.Hp = Math.Min(ww.MaxHp, ww.Hp + amount); } break;
            }
        }

        /// <summary>Sets the frame flag and takes its hit points down to a tenth. Returns what it gains back when it has risen.</summary>
        float MakeFrame(int id)
        {
            float give = 0;
            switch (Ids.Kind(id))
            {
                case Ids.KindBuilding: { Buildings.TryResolve(id, out int s); ref Building b = ref Buildings.items[s]; give = b.Hp * (1f - FrameHpShare); b.Hp -= give; b.Rising = true; break; }
                case Ids.KindBelt: { BeltPieces.TryResolve(id, out int s); ref BeltPiece p = ref BeltPieces.items[s]; give = p.Hp * (1f - FrameHpShare); p.Hp -= give; p.Rising = true; break; }
                case Ids.KindSplitter: { Splitters.TryResolve(id, out int s); ref Splitter f = ref Splitters.items[s]; give = f.Hp * (1f - FrameHpShare); f.Hp -= give; f.Rising = true; break; }
                case Ids.KindWall: { Walls.TryResolve(id, out int s); ref Wall w = ref Walls.items[s]; give = w.Hp * (1f - FrameHpShare); w.Hp -= give; w.Rising = true; break; }
            }
            return give;
        }

        void FinishFrame(int id, float give, bool rebuilt)
        {
            switch (Ids.Kind(id))
            {
                case Ids.KindBuilding: { Buildings.TryResolve(id, out int s); ref Building b = ref Buildings.items[s]; b.Hp = Math.Min(b.MaxHp, b.Hp + give); b.Rising = false; StartLight(ref b, Tick); break; }
                case Ids.KindBelt: { BeltPieces.TryResolve(id, out int s); ref BeltPiece p = ref BeltPieces.items[s]; p.Hp = Math.Min(p.MaxHp, p.Hp + give); p.Rising = false; break; }
                case Ids.KindSplitter: { Splitters.TryResolve(id, out int s); ref Splitter f = ref Splitters.items[s]; f.Hp = Math.Min(f.MaxHp, f.Hp + give); f.Rising = false; break; }
                case Ids.KindWall: { Walls.TryResolve(id, out int s); ref Wall w = ref Walls.items[s]; w.Hp = Math.Min(w.MaxHp, w.Hp + give); w.Rising = false; break; }
            }
            if (!rebuilt) CountBuilt(id);
        }

        /// <summary>21 Nov: a building the player placed now stands finished (Stats.BuildingsBuilt); belt junctions are belt work and not counted.</summary>
        void CountBuilt(int id)
        {
            if (Ids.Kind(id) != Ids.KindBuilding || !Buildings.TryResolve(id, out int s)) return;
            if (Tables.Buildings[Buildings.items[s].Kind].Role == BuildingRole.Merge) return;
            Stats.BuildingsBuilt++;
        }

        /// <summary>It goes after this many seconds and works on until then. The refund comes at the end.</summary>
        public void StartTakeDown(int id, float seconds, EventBuffer events)
        {
            PlaceOf(id, out var pos);
            int ticks = ToTicks(seconds), kind = SiteKind(id);
            bool ruin = Ids.Kind(id) == Ids.KindBuilding && Buildings.TryResolve(id, out int s) && Buildings.items[s].Wrecked;
            bool bridge = IsBridge(id);
            AddSite(new Site { Id = id, Kind = kind, Pos = pos, Down = true, Bridge = bridge, TicksLeft = ticks, Ticks = ticks, Ruin = ruin });
            events.Add(CoreEvents.TakeDownStarted, id, kind, bridge ? 1 : 0, seconds, pos);
        }

        /// <summary>Seconds Take down needs on it: half its build time.</summary>
        public float TakeDownSeconds(int id) => BuildSecondsOf(id) * 0.5f;

        public void CancelTakeDown(int id, EventBuffer events)
        {
            if (!siteAt.TryGetValue(id, out int i)) return;
            events.Add(CoreEvents.TakeDownCancelled, id, sites[i].Kind, sites[i].Bridge ? 1 : 0, 0, sites[i].Pos);
            DropSite(id);
        }

        /// <summary>Off the clock with no more said, the order of the others kept.</summary>
        public void DropSite(int id)
        {
            if (!siteAt.TryGetValue(id, out int at)) return;
            siteAt.Remove(id);
            siteCount--;
            for (int i = at; i < siteCount; i++) { sites[i] = sites[i + 1]; siteAt[sites[i].Id] = i; }
        }

        /// <summary>
        /// 26 Nov, rules 138 (his words: "once day, it should be instant like it was"): with work at its day pace again (WorkSlow 1), a repair
        /// begun at night (a Mend site) or a ruin put back at night (a rebuilt frame) finishes this tick, the health still owed all at once.
        /// A new building's own frame keeps its build time.
        /// </summary>
        bool DawnFinishes(in Site site) => Rules >= RulesDayMend && WorkSlow <= 1f && (site.Mend || (!site.Down && site.Ruin));

        /// <summary>Still what the clock was started for: not destroyed, and a thing coming down not turned into a ruin or back since.</summary>
        bool SiteStands(in Site site)
        {
            switch (Ids.Kind(site.Id))
            {
                case Ids.KindBuilding: return Buildings.TryResolve(site.Id, out int b) && (site.Down ? Buildings.items[b].Wrecked == site.Ruin : site.Mend ? !Buildings.items[b].Wrecked : Buildings.items[b].Rising);
                case Ids.KindBelt: return BeltPieces.TryResolve(site.Id, out _);
                case Ids.KindSplitter: return Splitters.TryResolve(site.Id, out _);
                case Ids.KindWall: return Walls.TryResolve(site.Id, out _);
                case Ids.KindStatic: return Nodes.TryResolve(site.Id, out _);
                default: return false;
            }
        }

        /// <summary>Each tick while anything is on the clock. Before the links are worked out, so what came down this tick is gone from them. Allocates nothing.</summary>
        void StepSites(EventBuffer events)
        {
            int keep = 0;
            for (int i = 0; i < siteCount; i++)
            {
                var site = sites[i];
                bool stands = SiteStands(site);
                if (stands && DawnFinishes(site)) { if (site.Mend) AddHp(site.Id, site.Give * (site.TicksLeft - 1) / site.Ticks); site.TicksLeft = 1; }   // rules 138: by day a night repair or rebuild is done at once
                if (stands && site.Mend) AddHp(site.Id, site.Give / site.Ticks);   // rules 101: a little every tick
                if (stands && --site.TicksLeft > 0)
                {
                    sites[keep] = site;
                    if (keep != i) siteAt[site.Id] = keep;
                    keep++;
                    continue;
                }
                siteAt.Remove(site.Id);
                if (!stands || site.Mend) continue;
                if (!site.Down)
                {
                    FinishFrame(site.Id, site.Give, site.Ruin);
                    events.Add(CoreEvents.BuildDone, site.Id, site.Kind, site.Bridge ? 1 : 0, 0, site.Pos);
                    continue;
                }
                if (Ids.Kind(site.Id) == Ids.KindStatic) { Nodes.TryResolve(site.Id, out int n); TakeDownNode(n, events); }
                else Remove(site.Id, true, events);
                events.Add(CoreEvents.TakeDownDone, site.Id, site.Kind, site.Bridge ? 1 : 0, 0, site.Pos);
            }
            siteCount = keep;
        }
    }
}
