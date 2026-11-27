using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Newtonsoft.Json.Linq;

namespace Hollowtide.Game
{
    /// <summary>
    /// 16 Nov, what he reads after a night (night trials): how it went, by rift and enemy kind, and who did the killing. Ids of the defences as
    /// content's counters name them: "arrow_tower+stone_arrow" (a tower and the ammo of its last shot), "unit:knight", "hero:sword", "hero:bow",
    /// "other" (a burn, a fall, anything with no shooter).
    /// </summary>
    public sealed partial class NightResult
    {
        public int Night, Attempt;
        public bool Lost;
        /// <summary>From the night's start (its dusk end) to its dawn or the defeat.</summary>
        public float Seconds;
        public int FireHpStart, FireHpLeft, FireHpMax, HeroDeaths;
        /// <summary>Rift name, then enemy kind, then count.</summary>
        public readonly Dictionary<string, Dictionary<string, int>> Spawned = new Dictionary<string, Dictionary<string, int>>(), Killed = new Dictionary<string, Dictionary<string, int>>(), Left = new Dictionary<string, Dictionary<string, int>>();
        /// <summary>Enemy kind to count of those that struck the Hearthfire.</summary>
        public readonly Dictionary<string, int> ReachedFire = new Dictionary<string, int>();
        /// <summary>Defence id (see the class) to enemies it gave the killing blow.</summary>
        public readonly Dictionary<string, int> KillsBy = new Dictionary<string, int>();
        /// <summary>Item to items the towers used (shots over the feed's shots per item, rounded up at the end).</summary>
        public readonly Dictionary<string, float> AmmoSpent = new Dictionary<string, float>();
        public readonly Dictionary<string, int> WallsLost = new Dictionary<string, int>(), BuildingsLost = new Dictionary<string, int>();
        /// <summary>
        /// 16 Nov (Yassine: "also give me the total damage dealt"): defence id (the KillsBy keys) to hit points it took off enemies, overkill left
        /// out; DamageTotal their sum. Hits a shield or an immunity stopped take nothing off and are counted in HitsBlocked instead.
        /// </summary>
        public readonly Dictionary<string, float> DamageBy = new Dictionary<string, float>();
        public float DamageTotal;
        public int HitsBlocked;
        /// <summary>What the enemies took off: the Hearthfire, wall pieces, the other buildings, units (the hero among them).</summary>
        public float DamageTakenFire, DamageTakenWalls, DamageTakenBuildings, DamageTakenUnits;
        /// <summary>16 Nov, rules 19: "cleared" (nobody alive, nobody to come) or "cap" (the night ran its longest: a finding, see Survivors).</summary>
        public string EndedBy = "cleared";
        /// <summary>At the cap: kind to count still alive or still to come.</summary>
        public readonly Dictionary<string, int> LeftAtEnd = new Dictionary<string, int>();
        /// <summary>At the cap: every enemy still alive, where, doing what, and how long it has not moved.</summary>
        public readonly List<CapSurvivor> Survivors = new List<CapSurvivor>();
        /// <summary>Boss kind to its hit points left at the end (0: killed).</summary>
        public readonly Dictionary<string, int> BossHpLeft = new Dictionary<string, int>();
        internal int StartTick;
        /// <summary>
        /// 19 Nov night (Yassine via design: "if just an ox or 2 killed the base, I would have handled them with the hero by hand"): the margin of a
        /// lost night. Enemy kind to the damage it did to the fire over the night, and in its last FireLastSeconds; and every enemy alive within
        /// MarginRadius of the fire when it fell, by kind (count, life left and full life, summed).
        /// </summary>
        [SaveAdded(25)] public readonly Dictionary<string, float> FireDamageBy = new Dictionary<string, float>(), FireDamageLast = new Dictionary<string, float>();
        [SaveAdded(25)] public readonly List<NearFire> NearFireAtFall = new List<NearFire>();
        [SaveAdded(25)] internal readonly List<FireBlow> fireBlows = new List<FireBlow>();
        public const float FireLastSeconds = 10f, MarginRadius = 15f;
    }

    /// <summary>19 Nov night: one blow on the fire (the lost night's margin).</summary>
    public sealed class FireBlow { public int Tick, Kind; public float Amount; }

    /// <summary>19 Nov night: the enemies of one kind alive near the fire when it fell.</summary>
    public sealed class NearFire { public string Kind; public int Count; public float LifeLeft, LifeFull; }

    /// <summary>16 Nov: one enemy alive when a night reached its cap: its kind, where, its state (walking, attacking, idle, no path) and seconds it has not moved.</summary>
    public sealed class CapSurvivor
    {
        public string Kind, State;
        public Vec2 Pos;
        public float StillSeconds;
        public int Id;
    }

    public sealed partial class Sim
    {
        /// <summary>16 Nov, rules 19: the night under way ends at its cap (not cleared): a finding.</summary>
        [SaveAdded(8)] internal bool nightCapped;
        /// <summary>The last night that reached its cap: who was still out (State.CapSurvivors); kept until the next one does.</summary>
        [SaveAdded(8)] internal List<CapSurvivor> capSurvivors;
        [SaveAdded(8)] internal Dictionary<string, int> capLeft;

        /// <summary>
        /// 16 Nov, rules 19 (Yassine: "waves of monsters don't stop coming from the rift, during the day and the night"): the day before night
        /// `day` sends its own rows (the night row's "day" block; past the last listed night, the last one's grown like the nights), each rift's
        /// groups spread from a quarter of the day to 15 s before dusk. They come in the day form; at dusk the ones still out stay and count in the night.
        /// </summary>
        internal void ScheduleDayWave()
        {
            if (World.Rules < World.RulesNightClear || Guided || Map.Endless != null || outcome != Outcome.Running || phase != Phase.Day) return;
            var own = NightOf(day);
            var last = LastListed();
            var rows = own?.Day;
            float grown = 1f;
            if (own == null && Endless(day, last) && last.Day != null) { rows = last.Day; grown = DetMath.Pow(Waves.AfterLast.CountGrowth, day - last.Night); }
            if (rows == null) return;
            float dayLen = PhaseTicks(Phase.Day) * SimTime.Dt, first = dayLen * Content.DayTrickleFromShare, end = Math.Max(first, dayLen - Content.DayTrickleEndsBeforeDuskSeconds);
            for (int i = 0; i < rifts.Count; i++)
            {
                if (!Live(i)) continue;
                foreach (var (name, e) in rows)
                {
                    if (name != rifts[i].Name) continue;
                    int count = (int)Math.Round(e.Count * grown * waveMultiplier);
                    if (count <= 0) continue;
                    // 19 Nov night, rules 82 (content): a row's "delaySeconds" starts its groups that far into the day, spread over the rest of it;
                    // "everySeconds" makes it a trickle, a group of its count every that many seconds from there to the day's end.
                    float from = World.Rules >= World.RulesDayRows && e.DelaySeconds > 0 ? Math.Min(end, e.DelaySeconds) : first;
                    if (World.Rules >= World.RulesDayRows && e.EverySeconds > 0)
                    {
                        float start = e.DelaySeconds > 0 ? Math.Min(end, e.DelaySeconds) : e.EverySeconds;
                        int beats = Math.Max(1, (int)Math.Floor((end - start) / e.EverySeconds) + 1);
                        World.AddTrickle(rifts[i].Pos, e.Enemy, count * beats, beats * e.EverySeconds, start, i + 1, RiftFacing(i));   // one job, not one a beat (64 jobs at most)
                        continue;
                    }
                    int groups = Math.Max(1, Math.Min(e.Groups, count));
                    float apart = groups > 1 ? (end - from) / (groups - 1) : 0f;
                    World.AddSpawnGroups(rifts[i].Pos, e.Enemy, count, groups, apart, i + 1, facing: RiftFacing(i), overSeconds: Content.PortalSpawnSeconds, startDelay: from);
                }
            }
        }

        /// <summary>A night at its cap (Yassine: "I'd rather spot bugs and blocked char"): every enemy still out and what is still to come, kept for the result, the state and an event.</summary>
        void CapReport()
        {
            var list = new List<CapSurvivor>();
            var left = new Dictionary<string, int>();
            var e = World.Enemies;
            var t = Content.Tables;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || t.Enemies[e.kind[s]].Stationary || (e.HomeRadius[s] > 0 && !e.Gathering[s])) continue;
                string state = ((EnemyState)e.state[s]).ToString().ToLowerInvariant();
                if (World.NoPath(s)) state = "no_path";
                else if (t.Enemy(e.kind[s]).Boss && e.stillFor[s] >= 3f && Crowded(s)) state = "blocked_by_crowd";   // 17 Nov (design): a boss held by a pack
                else if (World.Shooter(t.Enemies[e.kind[s]]) && e.stillFor[s] >= 3f && e.state[s] != (byte)EnemyState.Attacking) state = "shooter_stuck";   // 17 Nov (design): an archer with nothing it can hurt
                list.Add(new CapSurvivor { Id = e.IdOf(s), Kind = t.Enemies[e.kind[s]].Name, Pos = new Vec2(e.x[s], e.y[s]), State = state, StillSeconds = e.stillFor[s] });
                Bump(left, t.Enemies[e.kind[s]].Name);
            }
            var jobs = new List<(Vec2, int, int, float, int)>();
            World.PendingJobs(jobs);
            foreach (var j in jobs) { left.TryGetValue(t.Enemies[j.Item2].Name, out int n); left[t.Enemies[j.Item2].Name] = n + j.Item3; }
            capSurvivors = list; capLeft = left;
            events.Add((int)EventType.NightCapped, day, list.Count, 0, 0, Map.Hearthfire);
        }

        /// <summary>At least 4 others within its body and a metre and a half round it.</summary>
        bool Crowded(int s)
        {
            var e = World.Enemies;
            float r = Content.Tables.Enemies[e.kind[s]].Radius + 1.5f;
            int n = 0;
            for (int j = 0; j < e.High; j++)
                if (j != s && e.IsAlive(j) && (e.x[j] - e.x[s]) * (e.x[j] - e.x[s]) + (e.y[j] - e.y[s]) * (e.y[j] - e.y[s]) < r * r && ++n >= 4) return true;
            return false;
        }

        [SaveAdded(5)] internal bool nightTrials;
        /// <summary>The attempt of the night under way or last played (1 the first).</summary>
        [SaveAdded(5)] internal int nightAttempt;
        /// <summary>The night under way's counts, and the last night's result (null until a night ends; kept until the next night starts).</summary>
        [SaveAdded(5)] internal NightResult nightLive, nightResult;
        /// <summary>A defeat at night in trials: time stands until RetryNight (or trials off, which ends the game).</summary>
        [SaveAdded(5)] internal bool waitingRetry;
        /// <summary>Waves given by RetryNight or SetNightWave, by night, in place of the map's.</summary>
        [SaveAdded(5)] Dictionary<int, NightWaves> waveOverrides;
        [SaveAdded(5)] Dictionary<int, string> nightLastHit;
        [SaveAdded(5)] Dictionary<int, int> nightRiftOf;
        /// <summary>16 Nov: the night's enemies not yet dead, by id, with their kind: one gone with no death (off the field) is counted killed by "other" at the end, so every one adds up.</summary>
        [SaveAdded(6)] Dictionary<int, int> nightKindOf;
        /// <summary>The game at each dusk, by night, for RetryNight and GotoNight (17 Nov: kept with trials off too). Never saved: a resumed game has none until its next dusk.</summary>
        [NotSaved] Dictionary<int, byte[]> duskStates;
        /// <summary>17 Nov, GotoNight: attempts begun, by night, kept through every restore so the count goes on per night.</summary>
        [SaveAdded(10)] Dictionary<int, int> nightTries;
        /// <summary>17 Nov: GotoNight to a night this game plays on into: the attempt it starts as (0: counted at its dusk).</summary>
        [SaveAdded(10)] int gotoAttempt;
        /// <summary>17 Nov: a game that opens at night: the game before night 0's first wave, night 0's dusk for RetryNight once trials are on.</summary>
        [NotSaved] byte[] openingState;

        /// <summary>The World's hooks (delegates are not saved): set at creation and after every restore.</summary>
        void WireWorld()
        {
            World.OnEnemyDied = OnEnemyDied;
            World.OnEnemySpawned = OnWaveSpawned;
            World.EnemyHpScale = Content.EnemyHpScale; World.EnemyDamageScale = Content.EnemyDamageScale; World.ArmorLeavesAtLeast = Content.ArmorLeavesAtLeast;   // 18 Nov: content's tuning knobs, fresh at start and resume
            HandOverToWorld();   // wallblow-after-load: MoonComing and WallsShut are not saved; a loaded or copied game reads them at once, not a tick later
        }

        void OnWaveSpawned(int id, int tag)
        {
            var r = nightLive;
            if (r == null || nightRiftOf == null || !World.Enemies.TryResolve(id, out int s)) return;
            int ri = tag >= 1 && tag <= rifts.Count ? tag - 1 : -1;
            nightRiftOf[id] = ri;
            nightKindOf[id] = World.Enemies.kind[s];
            Bump(r.Spawned, RiftName(ri), Content.Tables.Enemies[World.Enemies.kind[s]].Name);
        }

        internal NightWaves OverrideOf(int night) => waveOverrides != null && waveOverrides.TryGetValue(night, out var w) ? w : null;

        /// <summary>The night RetryNight would play again now: the one under way or lost, else the one just ended (by day and at dusk). 0: none.</summary>
        internal int RetryTarget => phase == Phase.Night ? day : day - 1;

        internal bool CanRetryNight => nightTrials && duskStates != null && duskStates.ContainsKey(RetryTarget);

        /// <summary>At the end of dusk, before the night's first spawn: the game kept for RetryNight, and the night's counts begun.</summary>
        void NightBegins()
        {
            (duskStates = duskStates ?? new Dictionary<int, byte[]>())[day] = SaveState();   // 17 Nov: every game keeps its dusks, for GotoNight
            int attempt = gotoAttempt > 0 ? gotoAttempt : nightTrials && nightAttempt > 0 && nightResult != null && nightResult.Night == day ? nightAttempt : Tries(day) + 1;
            gotoAttempt = 0;
            (nightTries = nightTries ?? new Dictionary<int, int>())[day] = attempt;   // counted with trials off too: a first play is attempt 1
            if (!nightTrials) return;
            nightAttempt = attempt;
            BeginTally();
        }

        int Tries(int night) => nightTries != null && nightTries.TryGetValue(night, out int n) ? n : 0;

        /// <summary>The nights whose dusk this game keeps, for GotoNight (State.KeptDusks).</summary>
        internal List<int> KeptDusks()
        {
            var list = duskStates != null ? new List<int>(duskStates.Keys) : new List<int>();
            list.Sort();
            return list;
        }

        /// <summary>The game kept at that night's dusk (Sim.SaveState bytes), or null: for a run folder's per-dusk files.</summary>
        public byte[] DuskState(int night) => duskStates != null && duskStates.TryGetValue(night, out var b) ? b : null;

        void BeginTally()
        {
            ref readonly Building hf = ref World.Goal;
            nightLive = new NightResult { Night = day, Attempt = nightAttempt, StartTick = TickCount, FireHpStart = (int)Math.Ceiling(hf.Hp), FireHpMax = (int)hf.MaxHp };
            nightLastHit = new Dictionary<int, string>();
            nightRiftOf = new Dictionary<int, int>();
            nightKindOf = new Dictionary<int, int>();
            // 16 Nov (ui, the abbey's opening night: 2 kills listed for 6 deaths): counting may start with enemies already out (trials switched on
            // during a night): they are counted in as spawned, by their rift.
            var e = World.Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || Content.Tables.Enemies[e.kind[s]].Stationary) continue;
                int tag = e.tag[s], ri = tag >= 1 && tag <= rifts.Count ? tag - 1 : -1;
                nightRiftOf[e.IdOf(s)] = ri;
                nightKindOf[e.IdOf(s)] = e.kind[s];
                Bump(nightLive.Spawned, RiftName(ri), Content.Tables.Enemies[e.kind[s]].Name);
            }
        }

        /// <summary>The night's counts closed: at dawn, or on a defeat. Raises NightEnded.</summary>
        void NightEnds(bool lost)
        {
            var r = nightLive;
            if (r == null) return;
            nightLive = null;
            ref readonly Building hf = ref World.Goal;
            r.Lost = lost;
            if (nightCapped && capSurvivors != null)
            {
                r.EndedBy = "cap";
                r.Survivors.AddRange(capSurvivors);
                foreach (var kv in capLeft) r.LeftAtEnd[kv.Key] = kv.Value;
            }
            r.Seconds = (TickCount - r.StartTick) * SimTime.Dt;
            r.FireHpLeft = (int)Math.Max(0, Math.Ceiling(hf.Hp));
            var e = World.Enemies;
            var t = Content.Tables;
            if (lost)
            {
                int since = TickCount - (int)(NightResult.FireLastSeconds * SimTime.TicksPerSecond);
                foreach (var b in r.fireBlows) if (b.Tick >= since) { string kn = t.Enemies[b.Kind].Name; r.FireDamageLast.TryGetValue(kn, out float fd); r.FireDamageLast[kn] = fd + b.Amount; }
                var near = new Dictionary<string, NearFire>();
                for (int s = 0; s < e.High; s++)
                {
                    if (!e.IsAlive(s) || e.hp[s] <= 0 || Vec2.Dist(new Vec2(e.x[s], e.y[s]), hf.Pos) > NightResult.MarginRadius) continue;
                    var k = t.Enemies[e.kind[s]];
                    if (k.Stationary) continue;
                    if (!near.TryGetValue(k.Name, out var n)) near[k.Name] = n = new NearFire { Kind = k.Name };
                    n.Count++; n.LifeLeft += e.hp[s]; n.LifeFull += e.maxHp[s];
                }
                var names = new List<string>(near.Keys); names.Sort();
                foreach (var n in names) r.NearFireAtFall.Add(near[n]);
            }
            r.fireBlows.Clear();
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                int id = e.IdOf(s);
                if (!nightRiftOf.TryGetValue(id, out int ri)) continue;
                Bump(r.Left, RiftName(ri), t.Enemies[e.kind[s]].Name);
                if (t.Enemy(e.kind[s]).Boss) r.BossHpLeft[t.Enemies[e.kind[s]].Name] = (int)Math.Ceiling(e.hp[s]);
            }
            foreach (var kv in nightKindOf)
            {
                if (e.TryResolve(kv.Key, out _)) continue;                           // still out: in Left above
                nightRiftOf.TryGetValue(kv.Key, out int ri);
                Bump(r.Killed, RiftName(ri), t.Enemies[kv.Value].Name);              // gone with no death (off the field): it adds up as "other"
                Bump(r.KillsBy, "other");
            }
            foreach (var kv in r.Spawned)
                foreach (var k in kv.Value)
                {
                    int ek = t.FindEnemy(k.Key);
                    if (ek >= 0 && t.Enemy(ek).Boss && !r.BossHpLeft.ContainsKey(k.Key)) r.BossHpLeft[k.Key] = 0;
                }
            var ammo = new List<string>(r.AmmoSpent.Keys);
            foreach (var k in ammo) r.AmmoSpent[k] = (float)Math.Ceiling(r.AmmoSpent[k] - 0.001f);
            nightResult = r;
            nightLastHit = null; nightRiftOf = null; nightKindOf = null;
            events.Add((int)EventType.NightEnded, r.Night, r.Attempt, lost ? 1 : 0, 0, Map.Hearthfire);
        }

        string RiftName(int ri) => ri >= 0 && ri < rifts.Count ? rifts[ri].Name : "other";

        static void Bump(Dictionary<string, Dictionary<string, int>> d, string a, string b)
        {
            if (!d.TryGetValue(a, out var inner)) d[a] = inner = new Dictionary<string, int>();
            inner.TryGetValue(b, out int n);
            inner[b] = n + 1;
        }

        static void Bump(Dictionary<string, int> d, string a) { d.TryGetValue(a, out int n); d[a] = n + 1; }

        /// <summary>The defence a hit came from, as content's counters name it.</summary>
        string DefenceOf(int attacker)
        {
            var t = Content.Tables;
            if (attacker == heroUnitId && attacker != 0) return weapon == Weapon.Sword ? "hero:sword" : "hero:bow";
            if (World.Buildings.TryResolve(attacker, out int bs))
            {
                ref readonly Building b = ref World.Buildings.items[bs];
                string kind = t.Buildings[b.Kind].Name;
                return b.LastShotItem >= 0 ? kind + "+" + t.Items[b.LastShotItem] : kind;
            }
            if (World.Units.TryResolve(attacker, out int us)) return "unit:" + t.Units[World.Units.Kind[us]].Name;
            if (World.Traps.TryResolve(attacker, out int ts)) return "trap:" + t.Traps[World.Traps.items[ts].Kind].Name;   // 17 Nov, the stake trap
            return "other";
        }

        /// <summary>This tick's events into the night's counts (night trials, at night only).</summary>
        void TallyEvents(int from)
        {
            var r = nightLive;
            if (r == null) return;
            var t = Content.Tables;
            var span = events.Span;
            for (int i = from; i < span.Length; i++)
            {
                var ev = span[i];
                // 19 Nov night: every blow and shot on the fire, by kind (a blow raises EnemyStruck, a shot at a building EnemyShot)
                if ((ev.Type == CoreEvents.EnemyStruck || ev.Type == CoreEvents.EnemyShot) && ev.Other == hearthfireId && ev.Amount > 0 && ev.Kind >= 0 && ev.Kind < t.Enemies.Count)
                {
                    string kn = t.Enemies[ev.Kind].Name;
                    r.FireDamageBy.TryGetValue(kn, out float fd); r.FireDamageBy[kn] = fd + ev.Amount;
                    r.fireBlows.Add(new FireBlow { Tick = TickCount, Kind = ev.Kind, Amount = ev.Amount });
                    if (r.fireBlows.Count > 4096) r.fireBlows.RemoveRange(0, 1024);
                }
                switch (ev.Type)
                {
                    case CoreEvents.EnemySpawned:   // one dropped by another (a split, a necromancer's call): of the rift its maker came from
                        {
                            if (nightRiftOf.ContainsKey(ev.Id)) break;
                            int ri = nightRiftOf.TryGetValue(ev.Other, out int maker) ? maker : -1;
                            nightRiftOf[ev.Id] = ri;
                            nightKindOf[ev.Id] = ev.Kind;
                            Bump(r.Spawned, RiftName(ri), t.Enemies[ev.Kind].Name);
                            break;
                        }
                    case CoreEvents.Hit:
                        if (ev.Id == hearthfireId)
                        {
                            r.DamageTakenFire += ev.Amount;
                            if (World.Enemies.TryResolve(ev.Other, out int es) && !nightLastHit.ContainsKey(-ev.Other)) { nightLastHit[-ev.Other] = ""; Bump(r.ReachedFire, t.Enemies[World.Enemies.kind[es]].Name); }
                        }
                        else if (Ids.Kind(ev.Id) == Ids.KindEnemy)   // 16 Nov (the hero read "other"): the hit that kills is gone from the store by now; known by its id
                        {
                            string by = DefenceOf(ev.Other);
                            if (ev.Amount > 0f) nightLastHit[ev.Id] = by;
                            else if (!nightLastHit.ContainsKey(ev.Id)) nightLastHit[ev.Id] = by;
                            float hp = World.Enemies.TryResolve(ev.Id, out int hs) ? World.Enemies.hp[hs] : 0f;   // gone: its overkill is not known, the hit counts whole
                            float taken = hp < 0f ? Math.Max(0f, ev.Amount + hp) : ev.Amount;   // the hit that killed it: only what it had left
                            if (taken > 0f) { r.DamageBy.TryGetValue(by, out float had); r.DamageBy[by] = had + taken; r.DamageTotal += taken; ShareDamage(r, ev.Other, taken); }
                        }
                        else if (World.Walls.TryResolve(ev.Id, out _)) r.DamageTakenWalls += ev.Amount;
                        else if (World.Buildings.TryResolve(ev.Id, out _)) r.DamageTakenBuildings += ev.Amount;
                        else if (World.Units.TryResolve(ev.Id, out _)) r.DamageTakenUnits += ev.Amount;
                        break;
                    case CoreEvents.Bounced:
                        if (World.Enemies.TryResolve(ev.Id, out _)) r.HitsBlocked++;
                        break;
                    case CoreEvents.Died:
                        if (ev.Other == 1)
                        {
                            if (t.Enemies[ev.Kind].Stationary) break;
                            if (!nightRiftOf.TryGetValue(ev.Id, out int ri)) ri = -1;   // every death at night is in KillsBy, its rift "other" when unknown
                            nightKindOf.Remove(ev.Id);
                            Bump(r.Killed, RiftName(ri), t.Enemies[ev.Kind].Name);
                            Bump(r.KillsBy, nightLastHit.TryGetValue(ev.Id, out string by) && by.Length > 0 ? by : "other");
                        }
                        else if (ev.Id == heroUnitId) r.HeroDeaths++;
                        break;
                    case CoreEvents.WallDestroyed:
                        Bump(r.WallsLost, t.Walls[ev.Kind].Name);
                        break;
                    case CoreEvents.BuildingDestroyed:
                        Bump(r.BuildingsLost, t.Buildings[ev.Kind].Name);
                        break;
                    case CoreEvents.ShotFired:
                        if (World.Buildings.TryResolve(ev.Id, out int ts))
                        {
                            ref readonly Building b = ref World.Buildings.items[ts];
                            var feed = b.LastShotItem >= 0 ? t.Buildings[b.Kind].FeedByItem?[b.LastShotItem] : null;
                            if (feed == null) break;
                            string item = t.Items[b.LastShotItem];
                            r.AmmoSpent.TryGetValue(item, out float had);
                            r.AmmoSpent[item] = had + 1f / Math.Max(1, feed.ShotsPerItem);
                        }
                        break;
                }
            }
        }

        Result DoNightTrials(NightTrials c, bool apply)
        {
            if (!apply) return Result.Success;
            nightTrials = c.On;
            if (!c.On)
            {
                if (waitingRetry) { waitingRetry = false; End(Outcome.Lost); }
            }
            else if (phase == Phase.Night && nightLive == null) { nightAttempt = 1; BeginTally(); }   // switched on mid night: counted from here, no dusk kept
            if (c.On && openingState != null && !(duskStates != null && duskStates.ContainsKey(0)))
                (duskStates = duskStates ?? new Dictionary<int, byte[]>())[0] = openingState;   // 17 Nov: the opening night replays too
            return Result.Success;
        }

        NightWaves ReadWave(string json, int night, out string why)
        {
            why = null;
            if (string.IsNullOrWhiteSpace(json)) return null;
            try { return Content.ReadNightRow(json, night); }
            catch (Exception) { why = Reasons.BadWave; return null; }
        }

        Result DoSetNightWave(SetNightWave c, bool apply)
        {
            if (c.Night < 0 || (c.Night == day && phase == Phase.Night) || c.Night < day) return Result.Fail(Reasons.NightStarted);
            var w = ReadWave(c.Wave, c.Night, out string why);
            if (why != null || w == null) return Result.Fail(Reasons.BadWave);
            if (!apply) return Result.Success;
            (waveOverrides = waveOverrides ?? new Dictionary<int, NightWaves>())[c.Night] = w;
            nightCountsVersion++;
            if (phase == Phase.Dusk && c.Night == day) PreviewWaves();
            State.Refresh();
            return Result.Success;
        }

        Result DoRetryNight(RetryNight c, bool apply)
        {
            if (!CanRetryNight) return Result.Fail(Reasons.NoNightToRetry);
            int night = RetryTarget;
            var wave = ReadWave(c.Wave, night, out string why);
            if (why != null) return Result.Fail(Reasons.BadWave);
            if (!apply) return Result.Success;

            int attempt = nightAttempt;
            var lastResult = nightResult;
            RestoreDusk(night);
            if (wave != null) (waveOverrides = waveOverrides ?? new Dictionary<int, NightWaves>())[night] = wave;
            nightAttempt = Math.Max((lastResult != null && lastResult.Night == night ? lastResult.Attempt : attempt), Tries(night)) + 1;
            nightTries[night] = nightAttempt;
            BeginTally();
            StartNight();
            events.Add((int)EventType.NightRetried, night, nightAttempt, 0, 0, Map.Hearthfire);
            State.Refresh();
            return Result.Success;
        }

        /// <summary>
        /// The game kept at that night's dusk comes back. Kept through it: the run's log (the command under way in it), the dusks kept, the waves
        /// given, the attempts by night, the last result, the hooks. Night trials on, no defeat waiting.
        /// </summary>
        void RestoreDusk(int night)
        {
            var lines = new List<string>(playedLines);
            string saved = savedLines.ToString();
            int savedN = savedCount;
            var keepDusks = duskStates;
            var keepWaves = waveOverrides;
            var keepTries = nightTries;
            var lastResult = nightResult;
            var recorder = Recorder;
            Snapshot.ReadInto(keepDusks[night], this, SnapshotExternals());
            playedLines.Clear(); playedLines.AddRange(lines);
            savedLines.Clear(); savedLines.Append(saved); savedCount = savedN;
            duskStates = keepDusks;
            waveOverrides = keepWaves;
            nightTries = keepTries ?? new Dictionary<int, int>();
            nightCountsVersion++;
            WireWorld();
            Recorder = recorder;
            nightTrials = true;
            waitingRetry = false;
            nightResult = lastResult;
        }

        /// <summary>The rows of a map's waves.nights (a JSON array) for night `from` and later, read; null: none given. why: bad_wave.</summary>
        Dictionary<int, NightWaves> ReadWaves(string json, int from, out string why)
        {
            why = null;
            if (string.IsNullOrWhiteSpace(json)) return null;
            var list = new Dictionary<int, NightWaves>();
            try
            {
                foreach (var row in JArray.Parse(json))
                {
                    int n = (int?)row["night"] ?? -1;
                    if (n < from) continue;
                    var w = Content.ReadNightRow(row.ToString(Newtonsoft.Json.Formatting.None), n);
                    if (w != null) list[n] = w;
                }
            }
            catch (Exception) { why = Reasons.BadWave; return null; }
            return list;
        }

        Result DoGotoNight(GotoNight c, bool apply)
        {
            int night = c.Night;
            var waves = ReadWaves(c.Waves, night, out string why);
            if (why != null) return Result.Fail(Reasons.BadWave);
            bool kept = duskStates != null && duskStates.ContainsKey(night);
            bool ahead = night == day && phase != Phase.Night && outcome == Outcome.Running;   // this game has not begun it yet: it plays on into it
            if (!kept && !ahead) return Result.Fail(Reasons.NoDuskKept);
            if (!apply) return Result.Success;
            if (!ahead) RestoreDusk(night);
            else { nightTrials = true; waitingRetry = false; nightTries = nightTries ?? new Dictionary<int, int>(); }
            if (waves != null)   // the folder's waves are the truth from this night on: what was given before for those nights goes
            {
                if (waveOverrides != null) foreach (var n in new List<int>(waveOverrides.Keys)) if (n >= night) waveOverrides.Remove(n);
                foreach (var kv in waves) (waveOverrides = waveOverrides ?? new Dictionary<int, NightWaves>())[kv.Key] = kv.Value;
                nightCountsVersion++;
            }
            int attempt = Math.Max(Tries(night), Math.Max(0, c.PlayedBefore)) + 1;
            if (ahead)
            {
                gotoAttempt = attempt;
                if (phase == Phase.Dusk) PreviewWaves();
            }
            else
            {
                nightAttempt = attempt;
                nightTries[night] = attempt;
                BeginTally();
                StartNight();
            }
            events.Add((int)EventType.NightGone, night, attempt, ahead ? 0 : 1, 0, Map.Hearthfire);
            State.Refresh();
            return Result.Success;
        }
    }
}
