#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    public sealed partial class TowerTier
    {
        /// <summary>26 Nov, rules 131 (belt tiers): how fast fire eats it against the plain step (1); 0: it never catches fire. The tier row's "burnScale".</summary>
        [SaveAdded(34)] public float BurnScale = 1f;
    }

    public sealed partial class BeltSpec
    {
        /// <summary>26 Nov, rules 131: the belt row's "tiers" (plank, stone, iron in content), read by the same ReadTiers as every building; null none.</summary>
        [SaveAdded(34)] public TowerTier[]? Tiers;
    }

    // 26 Nov, rules 131 (his order of 25 Nov: "Can the belt also be upgraded? so they don't burn for example?", and a faster iron belt
    // against the cold; docs/why/BeltTiers.md, approved by shift-audit): a belt tile steps up its row's ladder like any building, one step at a time
    // (StepVerdict, the walls' rule 41). A step sets the tile's speed (RateScale of the plain belt's), its life (Hp, or HpScale of the plain
    // tile's, keeping the share it had) and how fast fire eats it (BurnScale, 0: it does not burn). Its items stay where they are; the slow of the
    // cold (BeltSpeedScale) applies on top of the tile's own speed (the mover reads BeltPiece.Speed). Every step is paid per tile and given back when it comes up.
    public sealed partial class World
    {
        /// <summary>The ladder step a belt tile stands on, or null for a plain tile.</summary>
        public TowerTier? BeltTier(in BeltPiece p) => p.Tier > 0 && Tables.Belt.Tiers != null && p.Tier <= Tables.Belt.Tiers.Length ? Tables.Belt.Tiers[p.Tier - 1] : null;

        /// <summary>A tile's own speed at this step of the belt's ladder (0 plain), metres a second, before the cold's BeltSpeedScale; 0 past the top.</summary>
        float BeltTierSpeed(int tier)
        {
            var tiers = Tables.Belt.Tiers;
            if (tier <= 0) return Tables.Belt.Speed;
            return tiers != null && tier <= tiers.Length ? Tables.Belt.Speed * tiers[tier - 1].RateScale : 0f;
        }

        /// <summary>
        /// 28 Nov, FTT-501 (the belt card): the most a tile at this step (0 plain) carries, items a minute (its speed over the spacing), and how
        /// fast an item travels, tiles a second. The cold's slow (BeltSpeedScale) is left out: the step's own figures. False, both 0, past the top.
        /// </summary>
        public bool BeltTopRate(int tier, out float itemsPerMinute, out float tilesPerSecond)
        {
            float speed = BeltTierSpeed(tier);
            itemsPerMinute = 60f * speed / Math.Max(0.01f, Tables.Belt.Spacing);
            tilesPerSecond = speed / Math.Max(0.01f, Grid.CellSize);
            return speed > 0f;
        }

        /// <summary>How fast fire eats this tile against a plain one (1): its step's BurnScale; 0 it does not catch fire.</summary>
        float BeltBurnScale(in BeltPiece p) => BeltTier(p)?.BurnScale ?? 1f;

        /// <summary>
        /// Of these belt tiles (ids), the ones that step up to step to (1 the first tier): each exactly one step below it. A bridge or water
        /// tile (their own prices), a frame or one coming down is left. Null when at least one steps; else the first reason: unknown_kind (no
        /// ladder, or rules before 131), top_tier, one_step, same_or_better, not_plain_belt, busy, no_target.
        /// </summary>
        public string? BeltStepsTo(IReadOnlyList<int> ids, int to, List<int> into)
        {
            into.Clear();
            var tiers = Tables.Belt.Tiers;
            if (Rules < RulesBeltTiers || tiers == null || tiers.Length == 0) return "unknown_kind";
            if (to > tiers.Length) return "top_tier";
            string? first = null;
            foreach (int id in ids)
            {
                if (!BeltPieces.TryResolve(id, out int s)) continue;
                ref readonly BeltPiece p = ref BeltPieces.items[s];
                if (p.Bridge || p.Water) { first ??= "not_plain_belt"; continue; }
                if (p.Rising || ComingDown(id)) { first ??= "busy"; continue; }
                string? why = StepWhy(StepVerdict(to, p.Tier + 1, to > p.Tier));
                if (why != null) { first ??= why; continue; }
                into.Add(id);
            }
            return into.Count > 0 ? null : first ?? "no_target";
        }

        /// <summary>These tiles stand at step to from now on (they were one below it): its speed, its life keeping the share they had, its burning.</summary>
        public void StepBelts(IReadOnlyList<int> ids, int to)
        {
            var t = Tables.Belt.Tiers![to - 1];
            foreach (int id in ids)
            {
                if (!BeltPieces.TryResolve(id, out int s)) continue;
                ref BeltPiece p = ref BeltPieces.items[s];
                float share = p.MaxHp > 0 ? p.Hp / p.MaxHp : 1f;
                if (t.Hp > 0) p.MaxHp = IsElevator(p.Id) ? t.Hp * Tables.Belt.ElevatorHp / Tables.Belt.PieceHp : t.Hp;   // rules 147: an elevator by the same share of its own life
                else if (t.HpScale > 0) p.MaxHp = BeltBaseHp(s) * t.HpScale;   // rules 147: an elevator scales its own life
                p.Hp = Math.Max(1f, share * p.MaxHp);
                p.Speed = BeltTierSpeed(to);
                p.Tier = (byte)to;
                if (t.BurnScale <= 0f) { p.BurnLeft = 0f; p.BurnDps = 0f; }   // it does not burn: a fire on it goes out
            }
            LinksChanged();
        }

        /// <summary>A belt tile coming up gives back what its steps cost, every step it took at its price (the plain tile's own price is RefundTiles').</summary>
        void RefundBeltSteps(int slot, int id, Vec2 at)
        {
            var tiers = Tables.Belt.Tiers;
            for (int i = 0; tiers != null && i < BeltPieces.items[slot].Tier && i < tiers.Length; i++) RefundTiles(1, id, at, tiers[i].Cost);
        }

        /// <summary>A belt tile catches (or keeps) fire (CaughtFire, Kind 2), as fast as its step lets it (BurnScale); one that does not burn is left.</summary>
        void LightBelt(int by, ref BeltPiece q, float secs, float dps, EventBuffer events)
        {
            float k = BeltBurnScale(q);
            if (k <= 0f) return;
            if (q.BurnLeft <= 0) events.Add(CoreEvents.CaughtFire, q.Id, 2, by, secs, q.Pos);
            q.BurnLeft = Math.Max(q.BurnLeft, secs);
            q.BurnDps = Math.Max(q.BurnDps, dps * k);
        }

        /// <summary>
        /// A fire walker touches the belt: every tile within reach stops its items for Tables.BeltBurnSeconds (limits "beltBurnSeconds"), times
        /// its step's BurnScale; one that does not burn is left. 14 Nov evening (the audit after FindSmash): only the tiles within reach, in
        /// slot order as the whole scan took them.
        /// </summary>
        internal void IgniteBelts(Vec2 pos, float reach, int enemyId, EventBuffer events)
        {
            foreach (int p in SlotsNear(pos, reach, buildings: false))
            {
                if (!BeltPieces.IsAlive(p)) continue;
                ref BeltPiece piece = ref BeltPieces.items[p];
                if (DistPointSegment(pos, piece.From, piece.To) > reach) continue;
                float k = BeltBurnScale(piece);
                if (k <= 0f) continue;
                if (piece.BurnLeft <= 0) events.Add(CoreEvents.BeltIgnited, piece.Id, -1, enemyId, 0, pos);
                piece.BurnLeft = Tables.BeltBurnSeconds * k;
            }
        }
    }
}
