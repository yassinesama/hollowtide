using System;
using System.Collections.Generic;
using System.Linq;
using Hollowtide.Core;
using Hollowtide.Game;
using Hollowtide.Headless;

namespace Hollowtide.ConceptLearner
{
    /// <summary>
    /// 26 Nov, card bot-reward (FTT-117), reward version "26 Nov p": what the new terms read, taken as a night starts from the game and from the
    /// facts the Recorder already reads at that tick (the bot's facts are measured once a tick, so reading them here adds no measure and moves no
    /// cache: the bot plays the same game as without this). The boss's life and the last group's arrival are watched through the night.
    /// </summary>
    public sealed partial class Recorder
    {
        public sealed class Nightfall
        {
            /// <summary>Goods in the fire's share of the pile (what no storehouse holds), all items counted one each.</summary>
            public double IdleGoods;
            /// <summary>A step of a tower is paid by what is left and not bought (upgrade:adds above zero).</summary>
            public bool StepUnbought;
            /// <summary>The next night's coverage as this night starts (cover:next have over need), -1 unknown.</summary>
            public double CoverNext = -1;
            /// <summary>Damage the ammo in the towers and in the storehouses can deal, against the life of the night's wave (and the next night's when it falls in the coldest season), capped at 1; -1 unknown.</summary>
            public double Reserve = -1;
            /// <summary>What the ruins of towers still standing cost again, when the fire's share of the pile pays each one's price (wood worth).</summary>
            public double RuinPrice;
            /// <summary>The bot's wall facts: wall pieces that close nothing, the life on the weakest road, the seconds tonight's wave needs to break through it.</summary>
            public double Useless, RoadLife, Hold;
            /// <summary>Seconds the fed towers need to kill tonight's whole wave (its life over what they deal a second), -1 when no tower can shoot.</summary>
            public double KillSeconds = -1;
        }
        public readonly Dictionary<int, Nightfall> AtNightfall = new Dictionary<int, Nightfall>();

        /// <summary>Per night: the life of the bosses that came and the life taken off them (a boss that died counts in full).</summary>
        public readonly Dictionary<int, (double life, double taken)> BossLife = new Dictionary<int, (double, double)>();
        readonly Dictionary<int, (int night, float max, float low)> bossSeen = new Dictionary<int, (int, float, float)>();
        /// <summary>Per night: the tick the last group arrived (the last time more monsters stood than the second before).</summary>
        public readonly Dictionary<int, int> LastArrival = new Dictionary<int, int>();

        /// <summary>Seconds from the night's last group to its last kill, -1 when not known.</summary>
        public double AfterLastGroupSeconds(int night) => LastArrival.TryGetValue(night, out int a) && HeroFight.TryGetValue(night, out var f) && f.last >= a && a > 0 ? (f.last - a) / 20.0 : -1;

        void ReadNightfall(Sim sim, int day)
        {
            var st = sim.State; var w = sim.World; var T = sim.Content.Tables;
            var n = new Nightfall();
            for (int i = 0; i < T.Items.Count; i++) n.IdleGoods += Math.Max(0, w.FireShare(i));
            if (Bot != null)
            {
                var f = new Dictionary<string, double>();
                foreach (var x in Bot.Facts()) f[x.Name] = x.Value;
                double G(string k) => f.TryGetValue(k, out double v) ? v : 0;
                n.StepUnbought = G("upgrade:adds") > 0;
                if (f.TryGetValue("cover:next:need", out double need)) n.CoverNext = need <= 0 ? 1 : Math.Min(1, G("cover:next:have") / need);
                n.Useless = G("walls:useless"); n.RoadLife = G("walls:road:life"); n.Hold = G("walls:hold:seconds");
            }
            // the towers: what they deal a second and what their ammo can deal; the storehouses' ammo at the best rate a standing tower gives it
            double dps = 0, stock = 0; var perItem = new double[T.Items.Count];
            int wood = st.ItemIndex("wood"), plank = st.ItemIndex("plank");
            for (int s = 0; s < st.Buildings.High; s++)
            {
                if (!st.Buildings.IsAlive(s)) continue;
                var b = st.Buildings.Items[s]; var k = T.Buildings[b.Kind];
                if (b.Rising || k.Role != BuildingRole.Tower || k.FeedByItem == null) continue;
                if (b.Wrecked)
                {
                    var price = w.PriceAt(b.Kind, b.Pos); bool pays = true; double worth = 0;
                    for (int i = 0; i < price.Items.Length; i++) { if (w.FireShare(price.Items[i]) < price.Counts[i]) pays = false; worth += price.Items[i] == plank ? price.Counts[i] * w.StandInRate : price.Counts[i]; }
                    if (pays) n.RuinPrice += worth;
                    continue;
                }
                double best = 0; bool holds = false;
                for (int i = 0; i < k.FeedByItem.Length; i++)
                {
                    if (!(k.FeedByItem[i] is ShotKind sk)) continue;
                    double hit = w.TowerShotDamage(b, sk);
                    perItem[i] = Math.Max(perItem[i], hit * sk.ShotsPerItem);
                    int shots = (b.Shots != null && i < b.Shots.Length ? b.Shots[i] : 0) + (b.Stock != null && i < b.Stock.Length ? b.Stock[i] * sk.ShotsPerItem : 0);
                    if (shots > 0) holds = true;
                    stock += shots * hit;
                    best = Math.Max(best, hit / Math.Max(1e-4, w.TowerReloadSeconds(b, sk)));
                }
                if (holds) dps += best;
            }
            for (int s = 0; s < st.Buildings.High; s++)
            {
                if (!st.Buildings.IsAlive(s) || st.Buildings.Items[s].Wrecked || !w.OwnStore(T.Buildings[st.Buildings.Items[s].Kind])) continue;
                var b = st.Buildings.Items[s];
                for (int i = 0; i < b.Stock.Length && i < perItem.Length; i++) stock += b.Stock[i] * perItem[i];
            }
            double life = WaveLife(sim, day);
            var cal = sim.Content.Calendar;
            if (cal.Seasons.Count > 1)
            {
                int per = Math.Max(1, cal.NightsPerSeason), next = Math.Min(cal.Seasons.Count - 1, day / per);
                if (cal.Seasons[next].RegrowMultiplier <= cal.Seasons.Min(x => x.RegrowMultiplier)) life += WaveLife(sim, day + 1);
            }
            n.Reserve = life <= 0 ? 1 : Math.Min(1, stock / life);
            double tonight = WaveLife(sim, day);
            n.KillSeconds = dps <= 0 ? -1 : tonight / dps;
            AtNightfall[day] = n;
        }

        /// <summary>The life of a night's wave: every group of its rows and its boss, at tonight's strength.</summary>
        static double WaveLife(Sim sim, int night)
        {
            var T = sim.Content.Tables; double life = 0;
            foreach (var r in PlanBot.WaveRows(sim, night)) life += r.Count * Math.Max(1, r.Groups) * T.Enemies[r.Enemy].Hp;
            foreach (var kv in PlanBot.BossRows(sim, night, _ => 0)) life += T.Enemies[kv.Key.Enemy].Hp * kv.Value.scale;
            return life * sim.World.SpawnStrength;
        }

        /// <summary>Once a second of a night: the bosses' life (lowest seen; one gone from the field died) and a rise in the monsters standing.</summary>
        void WatchBosses(Sim sim, int day, int alive)
        {
            var e = sim.World.Enemies; var T = sim.Content.Tables; var here = new HashSet<int>();
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || !(T.Enemies[e.Kind[s]] is GameEnemyKind g) || !g.Boss) continue;
                int id = e.IdOf(s); here.Add(id);
                bossSeen[id] = bossSeen.TryGetValue(id, out var was) ? (was.night, was.max, Math.Min(was.low, e.Hp[s])) : (day, e.MaxHp[s], e.Hp[s]);
            }
            double lifeAll = 0, taken = 0; bool any = false;
            foreach (var kv in bossSeen.Where(kv => kv.Value.night == day).ToList())
            {
                var (night, max, low) = kv.Value;
                if (!here.Contains(kv.Key)) { low = 0; bossSeen[kv.Key] = (night, max, 0); }
                lifeAll += max; taken += max - Math.Max(0, low); any = true;
            }
            if (any) BossLife[day] = (lifeAll, taken);
            if (alive > aliveLastSecond) LastArrival[day] = sim.TickCount;
            aliveLastSecond = alive;
        }
        int aliveLastSecond;
    }
}
