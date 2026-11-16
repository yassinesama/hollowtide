using System;

namespace Hollowtide.Core
{
    public sealed partial class World
    {
        /// <summary>
        /// 15 Nov, rules level 14 (Yassine: "merge wood and plank to wood only"): a game begun with planks moves to wood alone. Every plank in the
        /// pile becomes two wood (a plank paid two wood since 11 Nov); one anywhere else (a belt, a fork, a hopper, a tower's shots, a kite's claws)
        /// becomes one wood; what planks paid for a thing is forgotten, so a refund gives wood; plank walls and gates become the kind the content
        /// names for them (the wooden ones, which took their numbers), at the same share of their hit points. A standing retired maker (the
        /// sawmill) hands back what its batch under way took and from now on passes what it takes straight through (StepRecipe).
        /// Called once, by the game layer, when the rules go up past RulesOneWood.
        /// </summary>
        public void ToOneWood()
        {
            int plank = Tables.RetiredItem, wood = WoodItem;
            if (plank >= 0 && wood >= 0 && plank != wood)
            {
                if (pile[plank] != 0) { pile[wood] += Math.Max(0, pile[plank]) * StandInRate; pile[plank] = 0; }
                var gone = new System.Collections.Generic.List<long>();
                foreach (var key in refinedIn.Keys) if ((key & 0xFFFFF) == wood) gone.Add(key);
                foreach (var key in gone) refinedIn.Remove(key);
                if (StandInItem == plank) StandInItem = -1;

                for (int s = 0; s < BeltItems.High; s++) if (BeltItems.IsAlive(s) && BeltItems.item[s] == plank) BeltItems.item[s] = wood;
                for (int s = 0; s < Enemies.High; s++) if (Enemies.IsAlive(s) && Enemies.carry[s] == plank) Enemies.carry[s] = wood;
                for (int s = 0; s < Splitters.High; s++)
                {
                    if (!Splitters.IsAlive(s)) continue;
                    ref var f = ref Splitters.items[s];
                    for (int i = 0; i < f.CrossCount; i++) if (f.Crossing[i].Item == plank) f.Crossing[i].Item = wood;
                }
                for (int s = 0; s < Buildings.High; s++)
                {
                    if (!Buildings.IsAlive(s)) continue;
                    ref var b = ref Buildings.items[s];
                    var k = Tables.Buildings[b.Kind];
                    if (b.Crossing != null) for (int i = 0; i < b.CrossCount; i++) if (b.Crossing[i].Item == plank) b.Crossing[i].Item = wood;
                    if (b.Out != null && plank < b.Out.Length && b.Out[plank] > 0) { b.Out[wood] += b.Out[plank]; b.Out[plank] = 0; }
                    if (b.Stock != null && plank < b.Stock.Length && b.Stock[plank] > 0)
                    {
                        // A tower that cannot shoot wood keeps nothing it cannot use: those planks go to the pile as wood.
                        bool takes = k.Role != BuildingRole.Tower || (k.FeedByItem != null && k.FeedByItem[wood] != null);
                        if (takes) b.Stock[wood] += b.Stock[plank]; else { pile[wood] += b.Stock[plank]; b.StockTotal -= b.Stock[plank]; }
                        b.Stock[plank] = 0;
                    }
                    if (b.Shots != null && plank < b.Shots.Length && b.Shots[plank] > 0)
                    {
                        if (k.FeedByItem != null && k.FeedByItem[wood] != null) b.Shots[wood] += b.Shots[plank];
                        b.Shots[plank] = 0;
                    }
                    if (b.UnloaderItem == plank) b.UnloaderItem = wood;
                    if (b.LastShotItem == plank) b.LastShotItem = wood;
                    if (k.Role == BuildingRole.Tower && b.Ammo == plank) b.Ammo = BestAmmo(b, k);
                    // A retired maker's batch under way: what it took comes back out as it was.
                    if (k.Retired && b.Recipe >= 0 && b.Recipe < k.Recipes.Length && b.Out != null)
                    {
                        var rec = k.Recipes[b.Recipe];
                        for (int i = 0; i < rec.In.Length; i++) { int it = rec.In[i] == plank ? wood : rec.In[i]; b.Out[it] += rec.InCount[i]; b.OutTotal += rec.InCount[i]; }
                        b.Recipe = -1; b.Progress = 0;
                    }
                }
            }
            for (int s = 0; s < Walls.High; s++)
            {
                if (!Walls.IsAlive(s)) continue;
                ref var w = ref Walls.items[s];
                if (w.UpgradedFrom >= 0 && Tables.Walls[w.UpgradedFrom].Retired) w.UpgradedFrom = Tables.Walls[w.UpgradedFrom].RetiredAs;
                var wk = Tables.Walls[w.Kind];
                if (!wk.Retired || wk.RetiredAs < 0) continue;
                float share = w.MaxHp > 0 ? w.Hp / w.MaxHp : 1f;
                float max = Tables.Walls[wk.RetiredAs].Hp;
                w.Kind = wk.RetiredAs;
                if (w.UpgradedFrom == w.Kind) w.UpgradedFrom = -1;
                w.MaxHp = max; w.Hp = Math.Max(1f, max * share);
            }
        }

        /// <summary>15 Nov, rules level 14: a standing retired maker (the sawmill) passes what it takes straight through, one item a tick.</summary>
        bool PassesThrough(BuildingKind k) => k.Retired && Rules >= RulesOneWood;
    }
}
