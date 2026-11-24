#nullable enable
using System;
using System.Collections.Generic;
using Hollowtide.Core;
using Hollowtide.Bridge;
using Hollowtide.Game;
using G = Hollowtide.Game;

namespace Hollowtide.View
{
    public sealed partial class SnapshotFiller
    {
        /// <summary>23 Nov (card replay-click): the cards of every standing building and live monster, once a second; their objects reused.</summary>
        void FillCards(RenderSnapshot s)
        {
            if (s.CardsTick >= 0 && s.Tick >= s.CardsTick && s.Tick - s.CardsTick < Hollowtide.Core.SimTime.TicksPerSecond) return;
            s.CardsTick = s.Tick;
            var st = sim.State;
            int n = 0;
            var bs = st.Buildings;
            for (int slot = 0; slot < bs.High; slot++)
            {
                if (!bs.IsAlive(slot)) continue;
                if (n == s.BuildingCards.Count) s.BuildingCards.Add(new G.BuildingCard());
                if (st.FillBuildingCard(bs.IdOf(slot), s.BuildingCards[n])) n++;
            }
            if (s.BuildingCards.Count > n) s.BuildingCards.RemoveRange(n, s.BuildingCards.Count - n);
            n = 0;
            var es = sim.World.Enemies;
            for (int slot = 0; slot < es.High; slot++)
            {
                if (!es.IsAlive(slot)) continue;
                if (n == s.EnemyCards.Count) s.EnemyCards.Add(new G.EnemyCardView());
                if (st.FillEnemyCard(es.IdOf(slot), s.EnemyCards[n])) n++;
            }
            if (s.EnemyCards.Count > n) s.EnemyCards.RemoveRange(n, s.EnemyCards.Count - n);
        }
    }
}
