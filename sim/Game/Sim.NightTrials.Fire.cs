#nullable enable
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>
    /// 27 Nov, FTT-351 (the bots' lost abbey night: FireDamageBy runner_baby 495, ReachedFire empty, DamageTakenFire 0). A monster's blow on
    /// the fire raises EnemyStruck and a shot at it EnemyShot, never Hit, so the night count reads those for the fire: its damage by kind, the
    /// fire's damage taken and the monsters that reached it (each once). A ranged monster without a flying shot raises both for one blow:
    /// its EnemyShot is only the arrow to draw, the EnemyStruck counts.
    /// </summary>
    public sealed partial class Sim
    {
        void TallyFireBlow(NightResult r, in SimEvent ev)
        {
            var t = Content.Tables;
            if (ev.Other != hearthfireId || ev.Amount <= 0 || ev.Kind < 0 || ev.Kind >= t.Enemies.Count) return;
            if (ev.Type != CoreEvents.EnemyStruck && !(ev.Type == CoreEvents.EnemyShot && t.Enemies[ev.Kind].Shot != null)) return;
            string kn = t.Enemies[ev.Kind].Name;
            r.FireDamageBy.TryGetValue(kn, out float fd); r.FireDamageBy[kn] = fd + ev.Amount;
            r.fireBlows.Add(new FireBlow { Tick = TickCount, Kind = ev.Kind, Amount = ev.Amount });
            if (r.fireBlows.Count > 4096) r.fireBlows.RemoveRange(0, 1024);
            r.DamageTakenFire += ev.Amount;
            if (!nightLastHit.ContainsKey(-ev.Id)) { nightLastHit[-ev.Id] = ""; Bump(r.ReachedFire, kn); }
        }
    }
}
