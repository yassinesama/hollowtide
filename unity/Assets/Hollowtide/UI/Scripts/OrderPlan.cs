using System;
using System.Collections.Generic;

namespace Hollowtide.UI
{
    // Unit orders, Age of Mythology style but simple (docs/DESIGN.md "Units you can command", 10 Nov).
    // Pure: no Unity, so the Check~ project tests it. The selection is a list of GroupMember; the
    // hero is the member with id HeroMember (his real id goes in only when an order is sent).
    public static class OrderPlan
    {
        public const int HeroMember = -1;
        public const string HeroType = "hero";
        public const float DoubleSeconds = 0.35f, DoublePixels = 12f;

        public static GroupMember Hero => new GroupMember(HeroMember, GroupThing.Hero, HeroType, "Hero");

        // Two clicks close in time and place make a double click.
        public static bool IsDouble(float t0, float x0, float y0, float t1, float x1, float y1)
        {
            float dx = x1 - x0, dy = y1 - y0;
            return t1 >= t0 && t1 - t0 <= DoubleSeconds && dx * dx + dy * dy <= DoublePixels * DoublePixels;
        }

        // Shift click: in when it was out, out when it was in.
        public static List<GroupMember> Toggle(IList<GroupMember> members, GroupMember m)
        {
            var list = new List<GroupMember>();
            bool had = false;
            foreach (var x in members)
            {
                if (x.id == m.id && x.thing == m.thing) { had = true; continue; }
                list.Add(x);
            }
            if (!had) list.Add(m);
            return list;
        }

        // Adds the new ones, skipping those already in (shift with a box).
        public static List<GroupMember> Merge(IList<GroupMember> members, IList<GroupMember> more)
        {
            var list = new List<GroupMember>(members);
            foreach (var m in more)
                if (!list.Exists(x => x.id == m.id && x.thing == m.thing)) list.Add(m);
            return list;
        }

        static bool Walks(GroupMember m) => m.thing == GroupThing.Unit || m.thing == GroupThing.Hero;

        // Who walks on a move or an attack-move: the units, and the hero by his real id (0: the
        // game has not said it, he is left out and walks by his own command).
        public static List<int> MoveIds(IList<GroupMember> members, int heroId)
        {
            var ids = new List<int>();
            foreach (var m in members)
            {
                if (m.thing == GroupThing.Unit) ids.Add(m.id);
                else if (m.thing == GroupThing.Hero && heroId != 0) ids.Add(heroId);
            }
            return ids;
        }

        // Who shoots on an attack order: the walkers plus the towers (isTower on the kind).
        public static List<int> AttackIds(IList<GroupMember> members, int heroId, Func<string, bool> isTower)
        {
            var ids = MoveIds(members, heroId);
            foreach (var m in members)
                if (m.thing == GroupThing.Building && isTower != null && isTower(m.type)) ids.Add(m.id);
            return ids;
        }

        public static bool HasHero(IList<GroupMember> members)
        {
            if (members == null) return false;
            foreach (var m in members) if (m.thing == GroupThing.Hero) return true;
            return false;
        }

        public static bool CanMove(IList<GroupMember> members)
        {
            if (members == null) return false;
            foreach (var m in members) if (Walks(m)) return true;
            return false;
        }

        // A click on an enemy attacks it when units, the hero or a tower are selected.
        public static bool CanAttack(IList<GroupMember> members, Func<string, bool> isTower)
        {
            if (members == null) return false;
            foreach (var m in members)
                if (Walks(m) || (m.thing == GroupThing.Building && isTower != null && isTower(m.type))) return true;
            return false;
        }

        // Who speaks for an order: the first unit's kind, else the hero, else nobody (null).
        public static string VoiceKind(IList<GroupMember> members)
        {
            if (members == null) return null;
            foreach (var m in members) if (m.thing == GroupThing.Unit) return m.type;
            foreach (var m in members) if (m.thing == GroupThing.Hero) return HeroType;
            return null;
        }
    }

    // Ctrl and a number key 1 to 9 keep the selection under that number; the number alone takes it back.
    public class SavedGroups
    {
        public const int Slots = 9;
        readonly List<GroupMember>[] slots = new List<GroupMember>[Slots + 1];

        // An empty selection clears the number.
        public void Save(int slot, IList<GroupMember> members)
        {
            if (slot < 1 || slot > Slots) return;
            slots[slot] = members == null || members.Count == 0 ? null : new List<GroupMember>(members);
        }

        public List<GroupMember> Get(int slot) => slot < 1 || slot > Slots || slots[slot] == null ? new List<GroupMember>() : new List<GroupMember>(slots[slot]);

        public int Count(int slot) => slot < 1 || slot > Slots || slots[slot] == null ? 0 : slots[slot].Count;

        // Dead units and taken down buildings leave every group; a group left empty goes.
        public void Prune(Func<GroupMember, bool> alive)
        {
            for (int i = 1; i <= Slots; i++)
            {
                if (slots[i] == null) continue;
                slots[i].RemoveAll(m => !alive(m));
                if (slots[i].Count == 0) slots[i] = null;
            }
        }

        public void ClearAll() { for (int i = 0; i <= Slots; i++) slots[i] = null; }
    }
}
