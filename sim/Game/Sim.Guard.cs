using System;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // 19 Nov night (design, for content's style base runs: "towers kept full of stone arrows ... the hero present and fighting, not idle"):
    // two admin helpers for a headless night. DebugKeepHoppers keeps every tower that takes an item topped up with it; DebugHeroGuard keeps the
    // hero near a spot with his bow, shooting by a focus, walking back when he strays.
    public sealed partial class Sim
    {
        /// <summary>DebugKeepHoppers: the item kept in the towers, plus one (0: off).</summary>
        [SaveAdded(25)] internal int keepHoppersItem1;
        /// <summary>DebugHeroGuard: on, where, how far he may stray.</summary>
        [SaveAdded(25)] internal bool guardOn;
        [SaveAdded(25)] internal Vec2 guardPos;
        [SaveAdded(25)] internal float guardRadius;

        Result DoKeepHoppers(DebugKeepHoppers c, bool apply)
        {
            int item = -1;
            if (!string.IsNullOrEmpty(c.Item)) { item = Content.Tables.Items.Find(c.Item); if (item < 0) return Result.Fail(Reasons.UnknownKind); }
            if (apply) { keepHoppersItem1 = item + 1; if (item >= 0) TopUp(item); }
            return Result.Success;
        }

        Result DoHeroGuard(DebugHeroGuard c, bool apply)
        {
            if (c.Radius < 0 || float.IsNaN(c.Radius)) return Result.Fail(Reasons.BadShape);
            int code = string.IsNullOrEmpty(c.Focus) ? -2 : FocusCode(c.Focus);
            if (code == -1) return Result.Fail(Reasons.UnknownKind);
            if (!apply) return Result.Success;
            guardOn = c.Radius > 0; guardPos = c.Pos; guardRadius = c.Radius;
            if (code >= 0) { heroFocusFirst = code; if (HeroSlot(out int hs)) World.Units.focusFirst[hs] = code; }
            if (guardOn) GuardHero();
            return Result.Success;
        }

        void GuardStep()
        {
            if (keepHoppersItem1 > 0 && World.Tick % SimTime.TicksPerSecond == 0) TopUp(keepHoppersItem1 - 1);
            if (guardOn && World.Tick % 10 == 0) GuardHero();
        }

        delegate void TowerAction(ref Building tower, BuildingKind k);

        /// <summary>Does this to every tower on the map (its building and its kind), in slot order.</summary>
        void EachTower(TowerAction act)
        {
            var b = World.Buildings;
            for (int s = 0; s < b.High; s++)
            {
                if (!b.IsAlive(s)) continue;
                var k = Content.Tables.Buildings[b.items[s].Kind];
                if (k.Role == BuildingRole.Tower) act(ref b.items[s], k);
            }
        }

        /// <summary>Every standing tower that takes this item, filled to its hopper's top with it.</summary>
        void TopUp(int item)
        {
            EachTower((ref Building bd, BuildingKind k) =>
            {
                if (bd.Wrecked || item >= k.FeedByItem.Length || k.FeedByItem[item] == null) return;
                int room = k.HopperMax - bd.StockTotal;
                if (room > 0) { bd.Stock[item] += room; bd.StockTotal += room; }
                if (bd.Stock[item] > 0) bd.Ammo = item;
            });
        }

        /// <summary>The hero, alive: bow in hand, his focus kept, and back towards the guard spot when he is beyond its radius.</summary>
        void GuardHero()
        {
            if (!HeroAlive || !HeroSlot(out int hs)) return;
            if (weapon != Weapon.Bow) { weapon = Weapon.Bow; ApplyWeapon(); }
            World.Units.focusFirst[hs] = heroFocusFirst;
            if (Vec2.Dist(heroPos, guardPos) > guardRadius && !(task == HeroTask.Move && Vec2.Dist(taskPos, guardPos) <= guardRadius)) DoHeroMove(new HeroMove(guardPos), true);
        }
    }
}
