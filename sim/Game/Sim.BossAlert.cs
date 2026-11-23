#nullable enable
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 19 Nov night, rules 75 (Yassine accepted design's pick: "<Boss name> is coming, get ready"): from the dusk before a night with a boss the
    // sim says which boss is coming (BossComing at dusk, Clock.BossComing until dawn), and again when a boss appears on the map (BossArrived).
    public sealed partial class Sim
    {
        /// <summary>The boss kind tonight brings, told at dusk (or when one appears), -1 none; cleared at dawn.</summary>
        [SaveAdded(25)] internal int bossTonight = -1;

        /// <summary>At dusk: the coming night's bosses, each told once (BossComing), the first kept for the clock.</summary>
        void TellBossesAtDusk()
        {
            bossTonight = -1;
            if (World.Rules < GameRules.RulesBossAlert || Guided) return;
            int night = ComingNight();
            if (night <= 0) return;
            var rows = ComingWave(night, out int boss);
            var told = new List<int>(2);
            if (boss >= 0) TellBoss(boss, night, told);
            foreach (var r in rows) if (r.Count > 0 && r.Enemy >= 0 && r.Enemy < Content.Tables.Enemies.Count && Content.Tables.Enemy(r.Enemy).Boss) TellBoss(r.Enemy, night, told);   // a boss kind in the night's own rows (DebugSetNextNight, a map's rows)
            BossesOf(night, BossScratch);
            foreach (var (enemy, _, _) in BossScratch) TellBoss(enemy, night, told);
        }

        void TellBoss(int kind, int night, List<int> told)
        {
            if (kind < 0 || kind >= Content.Tables.Enemies.Count || told.Contains(kind)) return;
            told.Add(kind);
            if (bossTonight < 0) bossTonight = kind;
            events.Add((int)EventType.BossComing, 0, kind, night, 0, Map.Hearthfire);
        }

        /// <summary>The bosses already told as arrived (ids); a reload tells a living one again, which is harmless.</summary>
        [NotSaved] HashSet<int> bossesTold;

        /// <summary>After the world's step: a boss that came onto the map is told (BossArrived, with where), and kept for the clock if none was.</summary>
        void WatchBossArrivals(int from)
        {
            if (World.Rules < GameRules.RulesBossAlert || phase == Phase.Day && World.Enemies.Count == 0) return;
            var t = Content.Tables;
            var e = World.Enemies;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s) || e.hp[s] <= 0) continue;
                int k = e.kind[s];
                if (!t.Enemy(k).Boss) continue;
                int id = e.IdOf(s);
                if (!(bossesTold ??= new HashSet<int>()).Add(id)) continue;
                if (bossTonight < 0) bossTonight = k;
                // Other, the cause (sound's ask): 2 called by the necromancer (Summoned this tick), 1 with its wave's release at night (WaveStarted
                // covers it), 0 any other way (the day gathering on the dead soil, a roamer by day).
                int cause = phase == Phase.Night && !e.Gathering[s] ? 1 : 0;
                for (int i = from; i < events.Count; i++) if (events.Span[i].Type == CoreEvents.Summoned && events.Span[i].Other == id) { cause = 2; break; }
                events.Add((int)EventType.BossArrived, id, k, cause, 0, new Vec2(e.x[s], e.y[s]));
            }
        }
    }
}
