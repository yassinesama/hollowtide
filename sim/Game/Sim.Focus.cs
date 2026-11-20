using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // "Focus orders and the enemy card", DESIGN.md 11 Nov: a selected group's "Focus first" choice (SetFocus), kept on each unit and tower.
    public sealed partial class Sim
    {
        /// <summary>The hero's "Focus first", kept here too so it survives his death and respawn.</summary>
        internal int heroFocusFirst;

        /// <summary>The rule words SetFocus takes besides an enemy kind name.</summary>
        public static readonly string[] FocusWords = { "nearest", "boss", "flyers", "ranged", "lowest_hp", "strongest", "furthest" };

        /// <summary>A rule word or enemy kind name as a World.Focus* code; null or "" is none; -1 for a word this build does not know.</summary>
        internal int FocusCode(string rule)
        {
            if (string.IsNullOrEmpty(rule)) return World.FocusNone;
            switch (rule)
            {
                case "nearest": return World.FocusNearest;
                case "boss": return GameHooks.FocusBoss;
                case "flyers": return World.FocusFlyers;
                case "ranged": return World.FocusRanged;
                case "lowest_hp": return World.FocusLowestHp;
                case "strongest": return World.FocusStrongest;
                case "furthest": return World.FocusFurthest;
            }
            string name = rule.StartsWith("kind:") ? rule.Substring(5) : rule;
            var all = Content.Tables.Enemies;
            for (int i = 0; i < all.Count; i++) if (all[i].Name == name) return World.FocusKindBase + i;
            return -1;
        }

        /// <summary>A World.Focus* code as its rule word (an enemy kind as its name), null for none.</summary>
        internal string FocusWord(int code)
        {
            if (code == World.FocusNone) return null;
            if (code >= World.FocusKindBase) { int k = code - World.FocusKindBase; return k < Content.Tables.Enemies.Count ? Content.Tables.Enemies[k].Name : null; }
            return code >= 1 && code <= FocusWords.Length ? FocusWords[code - 1] : null;
        }

        /// <summary>The "Focus first" rule word of a unit (the hero included) or tower, by id: null when none is set or no such holder.</summary>
        public string FocusOf(int id)
        {
            if (id != 0 && id == heroUnitId) return FocusWord(heroFocusFirst);
            if (World.Units.TryResolve(id, out int us)) return FocusWord(World.Units.focusFirst[us]);
            if (World.Buildings.TryResolve(id, out int bs)) return FocusWord(World.Buildings.items[bs].FocusFirst);
            return null;
        }

        /// <summary>SetFocus: unknown_kind for a rule this build does not know; per id no_target for what is no living unit, hero or standing tower.</summary>
        Result DoSetFocus(SetFocus c, bool apply)
        {
            int code = FocusCode(c.Rule);
            if (code < 0) return Result.Fail(Reasons.UnknownKind);
            var u = World.Units;
            var answers = new List<UnitAnswer>(c.Ids == null ? 0 : c.Ids.Count);
            int taken = 0;
            if (c.Ids != null)
                foreach (int id in c.Ids)
                {
                    bool hero = id != 0 && id == heroUnitId;
                    int us = -1, bs = -1;
                    string why = null;
                    if (hero) { }
                    else if (u.TryResolve(id, out int s1) && u.hp[s1] > 0 && !u.special[s1]) us = s1;            // TryResolve fills its slot even when it says no
                    else if (World.Buildings.TryResolve(id, out int s2) && Content.Tables.Buildings[World.Buildings.items[s2].Kind].Role == BuildingRole.Tower && !World.Buildings.items[s2].Wrecked) bs = s2;
                    else why = Reasons.NoTarget;
                    answers.Add(new UnitAnswer { Id = id, Reason = why });
                    if (why != null) continue;
                    taken++;
                    if (!apply) continue;
                    if (hero) { heroFocusFirst = code; if (HeroSlot(out int hs)) u.focusFirst[hs] = code; }
                    else if (us >= 0) u.focusFirst[us] = code;
                    else World.Buildings.items[bs].FocusFirst = code;
                }
            var r = taken > 0 ? new Result(true, null) : Result.Fail(Reasons.NoTarget);
            r.PerUnit = answers;
            return r;
        }
    }
}
