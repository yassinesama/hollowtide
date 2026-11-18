using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 18 Nov (queue 7b, Yassine's play notes): advice the screen shows once a game. The sim says when (EventType.AdviceFired), content's
    // advice.json says what (rows keyed by these ids, a {side} word filled from the event).
    public sealed partial class Sim
    {
        /// <summary>The advice ids, by the index AdviceFired carries in its Id. New ones are appended, never reordered.</summary>
        public static readonly string[] AdviceIds = { "dragon_coming", "first_ox", "day_attack", "first_bats", "early_camps" };
        const int AdviceDragon = 0, AdviceOx = 1, AdviceDayAttack = 2, AdviceBats = 3, AdviceCamps = 4;

        /// <summary>Which advice has fired this game, one bit per AdviceIds index.</summary>
        [SaveAdded(15)] int adviceFired;

        /// <summary>Lumber camps under this many at the first dusk: early_camps fires.</summary>
        const int FewCamps = 3;

        /// <summary>Once a second: the first dragon, ox or flyer on the map, the first attack by day, too few camps at the first dusk.</summary>
        void AdviceStep()
        {
            if (TickCount % SimTime.TicksPerSecond != 0 || adviceFired == (1 << AdviceIds.Length) - 1) return;
            var e = World.Enemies;
            var t = Content.Tables;
            for (int s = 0; s < e.High; s++)
            {
                if (!e.IsAlive(s)) continue;
                var k = t.Enemies[e.kind[s]];
                var at = new Vec2(e.x[s], e.y[s]);
                if (k.BreathLength > 0 && k.BreathEverySeconds > 0) Advise(AdviceDragon, at);
                if (k.ChargeWithin > 0 && k.ChargeDamage > 0) Advise(AdviceOx, at);
                if (k.Flies) Advise(AdviceBats, at);
                if (phase == Phase.Day && !k.Stationary && e.HomeRadius[s] <= 0 && !e.Gathering[s]) Advise(AdviceDayAttack, at);
            }
            if (phase == Phase.Night && nightsSurvived == 0 && (adviceFired & (1 << AdviceCamps)) == 0)
            {
                int woods = t.NodeKinds.Find("woods"), camps = 0;
                for (int b = 0; b < World.Buildings.High; b++)
                {
                    if (!World.Buildings.IsAlive(b)) continue;
                    var bk = t.Buildings[World.Buildings.items[b].Kind];
                    if (bk.Role == BuildingRole.Extractor && bk.NodeKinds != null && System.Array.IndexOf(bk.NodeKinds, woods) >= 0) camps++;
                }
                if (camps < FewCamps) Advise(AdviceCamps, Map.Hearthfire, false);
                else adviceFired |= 1 << AdviceCamps;   // enough: never asked again
            }
        }

        void Advise(int which, Vec2 at, bool sided = true)
        {
            if ((adviceFired & (1 << which)) != 0) return;
            adviceFired |= 1 << which;
            int side = -1;
            if (sided)
            {
                float dx = at.x - Map.Hearthfire.x, dy = at.y - Map.Hearthfire.y;
                side = System.Math.Abs(dx) >= System.Math.Abs(dy) ? (dx >= 0 ? 1 : 3) : (dy >= 0 ? 0 : 2);
            }
            events.Add((int)EventType.AdviceFired, which, side, 0, 0, at);
        }
    }
}
