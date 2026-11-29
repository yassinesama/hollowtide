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
        /// <summary>The picture the cards were last worked out into (its CardsTick the fill's tick); null before the first.</summary>
        RenderSnapshot? cardsFrom;

        /// <summary>
        /// 23 Nov (card replay-click): the cards of every standing building and live monster, once a second; their objects reused. 29 Nov (his
        /// play: "In the barracks, the progression bar goes up and down"): once a second for the filler, not for each picture. The bridge takes
        /// its pictures in turn (four of them), and each used to keep its own second, so one frame showed a card filled up to a second before the
        /// last: the bar went back. Now a picture between two fills copies the last fill, so every picture shows the same cards.
        /// </summary>
        void FillCards(RenderSnapshot s)
        {
            var last = cardsFrom;
            if (last != null && last.CardsTick >= 0 && s.Tick >= last.CardsTick && s.Tick - last.CardsTick < Hollowtide.Core.SimTime.TicksPerSecond)
            {
                if (s != last && s.CardsTick != last.CardsTick) CopyCards(last, s);
                return;
            }
            cardsFrom = s;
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

        /// <summary>The cards of one picture into another, the same tick stamp; their objects reused.</summary>
        static void CopyCards(RenderSnapshot from, RenderSnapshot to)
        {
            to.CardsTick = from.CardsTick;
            int n = from.BuildingCards.Count;
            while (to.BuildingCards.Count < n) to.BuildingCards.Add(new G.BuildingCard());
            if (to.BuildingCards.Count > n) to.BuildingCards.RemoveRange(n, to.BuildingCards.Count - n);
            for (int i = 0; i < n; i++) to.BuildingCards[i].CopyFrom(from.BuildingCards[i]);
            n = from.EnemyCards.Count;
            while (to.EnemyCards.Count < n) to.EnemyCards.Add(new G.EnemyCardView());
            if (to.EnemyCards.Count > n) to.EnemyCards.RemoveRange(n, to.EnemyCards.Count - n);
            for (int i = 0; i < n; i++) to.EnemyCards[i].CopyFrom(from.EnemyCards[i]);
        }
    }
}
