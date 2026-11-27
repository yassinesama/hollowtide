#nullable enable
using System;
using System.Collections.Generic;

namespace Hollowtide.Core
{
    public sealed partial class BeltSpec
    {
        /// <summary>27 Nov, rules 147 (FTT-381): the row belt_elevator. Allowed: its ring is played. No row: a line across a cliff stays too_steep.</summary>
        [SaveAdded(48)] public bool ElevatorAllowed;
        /// <summary>The fire level it needs ("level"), its price once per elevator ("cost"), its life ("hp"), its frame's seconds ("buildSeconds").</summary>
        [SaveAdded(48)] public int ElevatorLevel = 1;
        [SaveAdded(48)] public Cost ElevatorCost = Cost.Free;
        [SaveAdded(48)] public float ElevatorHp = 120f, ElevatorBuildSeconds;
        /// <summary>"countsAsBeltTiles": how many belt tiles of a step of the belt's ladder it pays and gives back. "maxRiseTiles": the tallest cliff it climbs.</summary>
        [SaveAdded(48)] public float ElevatorTiles = 8f, ElevatorMaxRise = 4f;
    }

    /// <summary>
    /// One elevator: the two belt tiles of a line on either side of a cliff edge, bound as one. Lead is the tile things come onto first (the
    /// foot when it carries up, the top when it carries down), Tail the tile they leave by. Rise is the cliff's height in tiles. Hp is the life
    /// both tiles shared at the last count (one pool, SyncElevatorHp). Out is the side the line runs (a ruin lays its tail again that way).
    /// </summary>
    public struct ElevatorPair
    {
        public int Lead, Tail, LeadCell, TailCell;
        public float Rise, Hp;
        public byte Out;
    }

    /// <summary>What the drawing needs of one elevator: its two tiles (cells), carrying up or down, the rise in tiles, its step, its life.</summary>
    public struct ElevatorView
    {
        public int LeadId, TailId, FootCell, TopCell;
        public bool Up;
        public float Rise, Hp, MaxHp;
        public byte Tier;
    }

    // 27 Nov, rules 147, FTT-381 (his words: "a vertical elevator (just a plate that goes up and down, many plates going up non stop like an
    // escalator but vertical or slightly oblique), so that we can carry things up or down a cliff"; the design FTT-380, his yes the same
    // evening: dragging a belt lays it, no piece on the bar). A belt line drawn straight across a cliff edge lays an elevator on the tile at
    // the foot and the tile on top, where before it was refused too_steep. It is no second belt system: the two tiles are belt tiles of the
    // line, linked across the edge (BeltBars lets them, Grid.CliffBetween stays true for every walker), the first one longer by the rise so a
    // thing takes rise over the belt's speed longer and keeps the belt's spacing. Bound as one: the row's price once, one pool of life,
    // removed, destroyed, rebuilt and stepped up together, its steps paid as countsAsBeltTiles tiles. Its state lives in the dictionaries here.
    public sealed partial class World
    {
        public const int RulesElevator = 147;

        /// <summary>Lead tile id to the elevator; each of its two cells to its lead id; a destroyed one's ruin, by its lead id (the ruin in BeltGaps).</summary>
        [SaveAdded(48)] Dictionary<int, ElevatorPair>? elevators;
        [SaveAdded(48)] Dictionary<int, int>? elevatorAtCell;
        [SaveAdded(48)] Dictionary<int, ElevatorPair>? elevatorRuins;

        [NotSaved] readonly List<int> elevatorCells = new List<int>();
        [NotSaved] bool elevatorUnlocked = true;

        /// <summary>BeltGroundWhy's word for a cliff crossing that takes an elevator (never a refusal).</summary>
        const string ElevatorHere = "elevator";

        bool ElevatorsOn => Rules >= RulesElevator && Tables.Belt.ElevatorAllowed;

        /// <summary>The last CheckBelt's elevators: for each, its first tile then its second, in the line's order. Reused: copy to keep.</summary>
        public IReadOnlyList<int> ElevatorCells => elevatorCells;

        /// <summary>How many elevators stand.</summary>
        public int ElevatorCount => elevators?.Count ?? 0;

        /// <summary>CheckBelt starts: no elevator yet; unlocked, the fire has reached the row's level (the game says, the world does not know levels).</summary>
        void ElevatorCheckStart(bool unlocked) { elevatorCells.Clear(); elevatorUnlocked = unlocked; }

        /// <summary>The height between two cells, in tiles.</summary>
        float ElevatorRise(int a, int b) => Math.Abs(Grid.GroundHeight(b) - Grid.GroundHeight(a)) / Grid.CellSize;

        /// <summary>
        /// CheckBelt, the line's tile i across a cliff from tile i-1: too_steep with no elevator in these rules, ElevatorHere when the two
        /// take one, else why not: elevator_level (the fire is below the row's level), elevator_too_tall (higher than maxRiseTiles),
        /// elevator_needs_flat (a leaning or wet tile, or a water belt), elevator_straight (the line bends, starts or ends on one of the two,
        /// or the tile before is already an elevator's), blocked or forest (a tile not free).
        /// </summary>
        string ElevatorWhy(int i, bool water)
        {
            if (!ElevatorsOn) return "too_steep";
            int a = walkCells[i - 1], c = walkCells[i];
            if (!elevatorUnlocked) return "elevator_level";
            if (ElevatorRise(a, c) > Tables.Belt.ElevatorMaxRise + 1e-3f) return "elevator_too_tall";
            if (water || Grid.Leans(a) || Grid.Leans(c) || Grid.Swimmable(a) || Grid.Swimmable(c)) return "elevator_needs_flat";
            if (i < 2 || i > walkCells.Count - 2 || walkOuts[i - 2] != walkOuts[i - 1] || walkOuts[i] != walkOuts[i - 1] || elevatorCells.Contains(a)) return "elevator_straight";
            if (WallBars(a, c)) return "blocked";
            foreach (int t in new[] { a, c })
            {
                if (beltAt[t] > 0 || bridgeAt[t] > 0 || buildingAt[t] > 0 || forkAt[t] > 0) { RefusedCell = t; return "blocked"; }
                if (Grid.tree[t]) { RefusedCell = t; return "forest"; }
            }
            return ElevatorHere;
        }

        /// <summary>CheckBelt took tile i as an elevator's second: both are the elevator's, the first is no belt tile to pay.</summary>
        void ElevatorTile(int i, ref float newTiles)
        {
            elevatorCells.Add(walkCells[i - 1]);
            elevatorCells.Add(walkCells[i]);
            newTiles--;
        }

        /// <summary>
        /// The reason these tiles, bridges and elevators cannot be paid for together, or null: MissingForTiles, then each elevator's price on
        /// top of what the tiles and bridges take.
        /// </summary>
        public string? MissingForLine(float tiles, int bridges, int elevators)
        {
            string? why = MissingForTiles(tiles, bridges);
            if (why != null || elevators == 0) return why;
            var owed = new int[Tables.Items.Count];
            var c = Tables.Belt.CostPerTile;
            for (int i = 0; i < c.Items.Length; i++) owed[c.Items[i]] += Cost.Charge(Math.Max(0f, c.Counts[i] * tiles - TilePaidAhead[c.Items[i]]), 1f);
            var b = Tables.Belt.BridgeCost;
            for (int i = 0; i < b.Items.Length; i++) owed[b.Items[i]] += Cost.Charge(b.Counts[i], bridges);
            return MissingReasonAfter(Tables.Belt.ElevatorCost, elevators, owed);
        }

        /// <summary>AddBelt, after its tiles are laid: each pair of the line's tiles across a cliff edge becomes an elevator (the line was checked).</summary>
        void BindElevators()
        {
            if (!ElevatorsOn) return;
            for (int i = 1; i < walkCells.Count; i++)
            {
                int a = walkCells[i - 1], c = walkCells[i];
                if (!Grid.CliffBetween(a, c) || beltAt[a] == 0 || beltAt[c] == 0 || bridgeAt[a] > 0 || bridgeAt[c] > 0) continue;
                if (ElevatorAt(a) || ElevatorAt(c)) continue;
                BindElevator(beltAt[a] - 1, beltAt[c] - 1);
            }
        }

        /// <summary>These two belt tiles, the lead handing on to the tail across a cliff edge, are one elevator from now on.</summary>
        void BindElevator(int leadSlot, int tailSlot)
        {
            ref BeltPiece lead = ref BeltPieces.items[leadSlot];
            ref BeltPiece tail = ref BeltPieces.items[tailSlot];
            float rise = ElevatorRise(lead.Cell, tail.Cell);
            lead.Length = Grid.CellSize * (1f + rise);                     // the ride: one tile and the rise
            float hp = Tables.Belt.ElevatorHp;
            lead.MaxHp = lead.Hp = tail.MaxHp = tail.Hp = hp;
            (elevators ??= new Dictionary<int, ElevatorPair>())[lead.Id] = new ElevatorPair { Lead = lead.Id, Tail = tail.Id, LeadCell = lead.Cell, TailCell = tail.Cell, Rise = rise, Hp = hp, Out = lead.Out };
            elevatorAtCell ??= new Dictionary<int, int>();
            elevatorAtCell[lead.Cell] = lead.Id;
            elevatorAtCell[tail.Cell] = lead.Id;
            LinksChanged();
        }

        /// <summary>An elevator's tile stands on this cell.</summary>
        public bool ElevatorAt(int cell) => elevatorAtCell != null && elevatorAtCell.ContainsKey(cell);

        /// <summary>Two cells are the two tiles of one elevator: the belt passes between them, across the cliff.</summary>
        bool ElevatorJoins(int a, int b) => elevatorAtCell != null && elevatorAtCell.TryGetValue(a, out int x) && elevatorAtCell.TryGetValue(b, out int y) && x == y;

        /// <summary>The elevator this belt tile is part of (by id), false for none.</summary>
        bool ElevatorOf(int pieceId, out ElevatorPair pair)
        {
            pair = default;
            if (elevators == null || elevatorAtCell == null || !BeltPieces.TryResolve(pieceId, out int s)) return false;
            if (!elevatorAtCell.TryGetValue(BeltPieces.items[s].Cell, out int lead) || !elevators.TryGetValue(lead, out pair)) return false;
            return pair.Lead == pieceId || pair.Tail == pieceId;
        }

        /// <summary>This belt tile is one of an elevator's two.</summary>
        public bool IsElevator(int pieceId) => ElevatorOf(pieceId, out _);

        /// <summary>The other tile of this tile's elevator, 0 for none.</summary>
        public int ElevatorPartner(int pieceId) => ElevatorOf(pieceId, out var e) ? (e.Lead == pieceId ? e.Tail : e.Lead) : 0;

        /// <summary>Belt tiles (ids): each elevator tile's partner joins the list when it is not in it (an elevator steps whole).</summary>
        public void AddElevatorPartners(List<int> ids)
        {
            if (elevators == null || elevators.Count == 0) return;
            for (int i = ids.Count - 1; i >= 0; i--)
            {
                int other = ElevatorPartner(ids[i]);
                if (other != 0 && !ids.Contains(other)) ids.Add(other);
            }
        }

        /// <summary>What these belt tiles count as for a step's price: a plain tile 1, an elevator countsAsBeltTiles (on its lead, 0 on its tail).</summary>
        public float BeltTileWeight(IReadOnlyList<int> ids)
        {
            float n = 0;
            foreach (int id in ids) n += ElevatorOf(id, out var e) ? (e.Lead == id ? Tables.Belt.ElevatorTiles : 0f) : 1f;
            return n;
        }

        /// <summary>A belt tile's life at a step that scales it (HpScale): an elevator's from its own row's life.</summary>
        float BeltBaseHp(int slot) => IsElevator(BeltPieces.items[slot].Id) ? Tables.Belt.ElevatorHp : Tables.Belt.PieceHp;

        /// <summary>
        /// Once a tick, before the dead are counted: each elevator's two tiles share one life. A blow on either is taken from both; a mend
        /// or a frame rising on either gives to both.
        /// </summary>
        void SyncElevatorHp()
        {
            if (elevators == null || elevators.Count == 0) return;
            foreach (int lead in new List<int>(elevators.Keys))
            {
                var e = elevators[lead];
                if (!BeltPieces.TryResolve(e.Lead, out int a) || !BeltPieces.TryResolve(e.Tail, out int b)) continue;
                ref BeltPiece pa = ref BeltPieces.items[a];
                ref BeltPiece pb = ref BeltPieces.items[b];
                if (pa.Hp == e.Hp && pb.Hp == e.Hp) continue;
                float hp = pa.Hp;                                               // both moved alike (a step of the ladder, a frame rising): as one
                if (pa.Hp != pb.Hp)
                {
                    float lost = Math.Max(0f, e.Hp - pa.Hp) + Math.Max(0f, e.Hp - pb.Hp), gained = Math.Max(0f, pa.Hp - e.Hp) + Math.Max(0f, pb.Hp - e.Hp);
                    hp = Math.Min(Math.Max(pa.MaxHp, pb.MaxHp), e.Hp - lost + gained);
                }
                pa.Hp = pb.Hp = hp;
                e.Hp = hp;
                elevators[lead] = e;
            }
        }

        /// <summary>
        /// A belt tile with no life left: when it is an elevator's, the elevator falls whole and leaves one ruin, its lead tile's, kept with what
        /// it needs to be laid again (ElevatorRuins). True: handled, the caller leaves no ruin of its own.
        /// </summary>
        bool ElevatorFalls(int slot)
        {
            if (!ElevatorOf(BeltPieces.items[slot].Id, out var e) || !BeltPieces.TryResolve(e.Lead, out int lead)) return false;
            LeaveBeltRuin(BeltPieces.items[lead]);
            (elevatorRuins ??= new Dictionary<int, ElevatorPair>())[e.Lead] = e;
            return true;
        }

        /// <summary>
        /// FreeBeltTile, a tile coming off the map: when it is an elevator's, the elevator is no more. Its other tile's slot, to free as well, or
        /// -1.
        /// </summary>
        int UnbindElevator(int slot)
        {
            if (!ElevatorOf(BeltPieces.items[slot].Id, out var e)) return -1;
            elevators!.Remove(e.Lead);
            elevatorAtCell!.Remove(e.LeadCell);
            elevatorAtCell.Remove(e.TailCell);
            LinksChanged();
            int other = BeltPieces.items[slot].Id == e.Lead ? e.Tail : e.Lead;
            return BeltPieces.TryResolve(other, out int o) ? o : -1;
        }

        /// <summary>Taken up whole: its row's price and every step it took (countsAsBeltTiles tiles of each) back. False: not an elevator's tile.</summary>
        bool RefundElevator(int slot, int id, Vec2 at)
        {
            if (!ElevatorOf(id, out _)) return false;
            Refund(Tables.Belt.ElevatorCost, 1f, id, at);
            var tiers = Tables.Belt.Tiers;
            for (int i = 0; tiers != null && i < BeltPieces.items[slot].Tier && i < tiers.Length; i++) RefundTiles(Tables.Belt.ElevatorTiles, id, at, tiers[i].Cost);
            return true;
        }

        /// <summary>The ruin of an elevator: what it was worth whole (its row's price and its steps), null for any other ruin.</summary>
        Cost? ElevatorRuinWorth(in BeltGap r)
        {
            if (elevatorRuins == null || !elevatorRuins.ContainsKey(r.Id)) return null;
            var worth = Tables.Belt.ElevatorCost;
            var tiers = Tables.Belt.Tiers;
            for (int i = 0; tiers != null && i < r.Tier && i < tiers.Length; i++)
                for (int k = 0; k < (int)Math.Ceiling(Tables.Belt.ElevatorTiles - 1e-4f); k++) worth = Cost.Sum(worth, tiers[i].Cost);
            return worth;
        }

        /// <summary>The ruin of an elevator cannot be laid again while its second tile is taken: blocked. Null otherwise (any other ruin too).</summary>
        string? ElevatorRuinWhy(in BeltGap r)
        {
            if (elevatorRuins == null || !elevatorRuins.TryGetValue(r.Id, out var e)) return null;
            int t = e.TailCell;
            return beltAt[t] > 0 || bridgeAt[t] > 0 || buildingAt[t] > 0 || forkAt[t] > 0 ? "blocked" : null;
        }

        /// <summary>RestoreBeltRuin laid an elevator's lead tile again (newLead): its tail with it, bound, both at the step it had.</summary>
        void RestoreElevator(int oldLead, int newLead, byte tier)
        {
            if (elevatorRuins == null || !elevatorRuins.TryGetValue(oldLead, out var e)) return;
            elevatorRuins.Remove(oldLead);
            if (!BeltPieces.TryResolve(newLead, out int lead)) return;
            int tail = AddBeltTile(e.TailCell, e.Out, Opposite(e.Out));
            BeltPieces.TryResolve(tail, out int ts);
            BindElevator(lead, ts);
            if (tier > 0) StepBelts(new[] { newLead, tail }, tier);
            SyncElevatorTo(newLead);
        }

        /// <summary>The pool of this elevator is what its lead tile has now (after a step set both).</summary>
        void SyncElevatorTo(int lead)
        {
            if (elevators == null || !elevators.TryGetValue(lead, out var e) || !BeltPieces.TryResolve(lead, out int s)) return;
            e.Hp = BeltPieces.items[s].Hp;
            elevators[lead] = e;
        }

        /// <summary>A frame for this belt tile rises this many seconds: an elevator's lead its row's buildSeconds, its tail none; null any other.</summary>
        float? ElevatorSeconds(int id) => ElevatorOf(id, out var e) ? (e.Lead == id ? Tables.Belt.ElevatorBuildSeconds : 0f) : (float?)null;

        /// <summary>
        /// How far along its elevator a belt item is, 0 coming onto the lead tile to 1 leaving the tail; -1 when it rides no elevator (or for -1).
        /// The drawing shows it on a plate the whole way (his rule of 27 Nov: no belt item is ever hidden).
        /// </summary>
        public float ElevatorRide(int itemSlot)
        {
            if (itemSlot < 0 || elevators == null || elevators.Count == 0 || !BeltItems.IsAlive(itemSlot)) return -1f;
            int slot = BeltItems.piece[itemSlot];
            if (!ElevatorOf(BeltPieces.items[slot].Id, out var e) || !BeltPieces.TryResolve(e.Lead, out int a) || !BeltPieces.TryResolve(e.Tail, out int b)) return -1f;
            float total = BeltPieces.items[a].Length + BeltPieces.items[b].Length, at = BeltItems.dist[itemSlot] + (slot == b ? BeltPieces.items[a].Length : 0f);
            return total > 0 ? Math.Min(1f, Math.Max(0f, at / total)) : 0f;
        }

        /// <summary>Every standing elevator, for the drawing, in lead id order.</summary>
        public void ElevatorsInto(List<ElevatorView> into)
        {
            into.Clear();
            if (elevators == null) return;
            var leads = new List<int>(elevators.Keys);
            leads.Sort();
            foreach (int id in leads)
            {
                var e = elevators[id];
                if (!BeltPieces.TryResolve(e.Lead, out int a)) continue;
                ref readonly BeltPiece p = ref BeltPieces.items[a];
                bool up = Grid.GroundHeight(e.TailCell) > Grid.GroundHeight(e.LeadCell);
                into.Add(new ElevatorView { LeadId = e.Lead, TailId = e.Tail, FootCell = up ? e.LeadCell : e.TailCell, TopCell = up ? e.TailCell : e.LeadCell, Up = up, Rise = e.Rise, Hp = p.Hp, MaxHp = p.MaxHp, Tier = p.Tier });
            }
        }
    }
}
