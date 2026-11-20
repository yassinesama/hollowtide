using System;
using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    /// <summary>One damage kind on an enemy card: Scale is what a hit of that kind does (0 immune, 0.5 half, 2 double).</summary>
    public struct DamageLine
    {
        public string Kind;
        public float Scale;
    }

    /// <summary>
    /// The enemy card (DESIGN.md "Focus orders and the enemy card", 11 Nov). From EnemyKindCard: a kind as it would come tonight (hit points and
    /// damage times the night's strength), Id 0 and SpecialIn -1. From EnemyCard: one live enemy, its own hit points and SpecialIn, the seconds
    /// before its special comes again (0: ready, or as soon as something is in reach).
    /// Special: "breath", "crush", "charge", "dive", "fire_arrow", "raise", "summon", "spawn", "freeze", "leap", "shield", or null for none.
    /// </summary>
    public struct EnemyCard
    {
        public int Id, Kind;
        public string Name;
        public float Hp, MaxHp, Damage, AttacksPerSecond, Speed, Armor, AttackRange;
        public bool Flies, Boss, OnlyTowersHurt;
        public string Special;
        public float SpecialEverySeconds, SpecialIn;
    }

    public sealed partial class State
    {
        /// <summary>A kind's card as it would come now (World.SpawnStrength: tonight's hit point and damage scale). Fills resists (Scale below 1) and weakTo (above 1).</summary>
        public EnemyCard EnemyKindCard(int kind, List<DamageLine> resists, List<DamageLine> weakTo)
        {
            float strength = sim.World.SpawnStrength;
            var k = sim.Content.Tables.Enemies[kind];
            var c = Card(kind, strength, resists, weakTo);
            c.Hp = c.MaxHp = k.Hp * strength;
            c.SpecialIn = -1;
            return c;
        }

        /// <summary>One live enemy's card by id; false when it is gone. Fills resists and weakTo as EnemyKindCard does.</summary>
        public bool EnemyCard(int enemyId, out EnemyCard card, List<DamageLine> resists, List<DamageLine> weakTo)
        {
            var e = sim.World.Enemies;
            card = default;
            if (!e.TryResolve(enemyId, out int s) || e.hp[s] <= 0) return false;
            card = Card(e.kind[s], e.strength[s], resists, weakTo);
            card.Id = enemyId;
            card.Hp = e.hp[s];
            card.MaxHp = e.maxHp[s];
            switch (card.Special)
            {
                case "breath": case "crush": case "charge": case "dive": card.SpecialIn = e.abilityIn[s]; break;
                case "fire_arrow": card.SpecialIn = e.fireArrowIn[s]; break;
                case "raise": card.SpecialIn = e.raiseIn[s]; break;
                case "summon": card.SpecialIn = e.nextSummon[s] >= 0 ? e.summonIn[s] : -1; break;     // -1: every kind already called
                case "spawn": card.SpecialIn = e.spawnCooldown[s]; break;
                default: card.SpecialIn = 0; break;
            }
            card.SpecialIn = card.SpecialIn < 0 ? -1 : Math.Max(0f, card.SpecialIn);
            return true;
        }

        EnemyCard Card(int kind, float strength, List<DamageLine> resists, List<DamageLine> weakTo)
        {
            var k = sim.Content.Tables.Enemies[kind];
            resists?.Clear();
            weakTo?.Clear();
            for (int d = 0; d < DamageKinds.Count; d++)
            {
                float m = k.DamageMultiplier[d];
                var line = new DamageLine { Kind = DamageKinds.Name((DamageKind)d), Scale = m };
                if (m < 1f) resists?.Add(line);
                else if (m > 1f) weakTo?.Add(line);
            }
            string special = null;
            float every = 0;
            if (k.BreathLength > 0 && k.BreathEverySeconds > 0) { special = "breath"; every = k.BreathEverySeconds; }
            else if (k.SmashRadius > 0 && k.SmashEverySeconds > 0) { special = "crush"; every = k.SmashEverySeconds; }
            else if (k.ChargeWithin > 0) { special = "charge"; every = k.ChargeRecoverySeconds; }
            else if (k.DiveEverySeconds > 0) { special = "dive"; every = k.DiveEverySeconds; }
            else if (k.FireArrowEverySeconds > 0) { special = "fire_arrow"; every = k.FireArrowEverySeconds; }
            else if (k.RaiseEverySeconds > 0) { special = "raise"; every = k.RaiseEverySeconds; }
            else if (k.SummonEverySeconds > 0 && k.Summons.Length > 0) { special = "summon"; every = k.SummonEverySeconds; }
            else if (k.SpawnsKind >= 0 && k.SpawnEverySeconds > 0) { special = "spawn"; every = k.SpawnEverySeconds; }
            else if (k.FreezesTowerSeconds > 0) { special = "freeze"; every = 0; }
            else if (k.LeapsWallLevel > 0) { special = "leap"; every = 0; }
            else if (k.ShieldArcDegrees > 0) { special = "shield"; every = 0; }
            return new EnemyCard
            {
                Kind = kind, Name = k.Name,
                Damage = k.Damage * strength, AttacksPerSecond = k.AttacksPerSecond, Speed = k.Speed, Armor = k.Armor, AttackRange = k.AttackRange,
                Flies = k.Flies, Boss = ((GameEnemyKind)k).Boss, OnlyTowersHurt = k.OnlyTowersHurt,
                Special = special, SpecialEverySeconds = every,
            };
        }
    }
}
