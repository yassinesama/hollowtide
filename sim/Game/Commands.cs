using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // What the screen asks the sim to do. One record per action (CONTRACT.md section 4).

    public abstract record Command;
    /// <summary>rotation is 0, 90, 180 or 270 degrees.</summary>
    public record PlaceBuilding(string Kind, Vec2 Pos, int Rotation) : Command
    {
        /// <summary>
        /// 13 Nov evening: true when the player placed it by hand (ui sets it). A junction placed by the player takes in the loose belt ends touching
        /// it (World.LooseEndJoin). Null (bots, scripts, old logs): the rules before.
        /// </summary>
        [field: SaveAdded] public bool? ByPlayer { get; init; }
    }
    /// <summary>A polyline of straight, axis aligned segments. The sim splits it into pieces.</summary>
    public record PlaceBelt(List<Vec2> Points) : Command
    {
        /// <summary>Set by the snap: its ends made it flow against the way it was drawn. Not an input.</summary>
        public bool Reversed { get; init; }
        /// <summary>Null for the plain belt, "belt_water" for the water belt (only on water; reasons water and not_water).</summary>
        public string Kind { get; init; }
        /// <summary>
        /// 13 Nov evening (Yassine: a line started beside a building must not take from it; the screen knows where the drag began): the building
        /// the drag was pressed on, 0 for open ground or a belt. With 0 the first tile takes from no building beside it and the line is not
        /// turned round by its neighbours. Null (old logs, bots, the guided start): the rules before.
        /// </summary>
        [field: SaveAdded] public int? PressedOn { get; init; }
        /// <summary>The same for where the drag was released: with 0 the last tile is not bent into a taker beside it.</summary>
        [field: SaveAdded] public int? ReleasedOn { get; init; }
    }
    /// <summary>
    /// One belt tile at Pos, its items leaving by ToSide (0 north, 1 east, 2 south, 3 west) unless its neighbours say the other way. On an open
    /// end it turns that tile. Check and Apply return Tiles: the new tile and the existing ones whose look changes.
    /// </summary>
    public record PlaceBeltPiece(Vec2 Pos, int ToSide) : Command
    {
        /// <summary>Null for the plain belt, "belt_water" for the water belt.</summary>
        public string Kind { get; init; }
    }
    public record PlaceSplitter(Vec2 Pos, int Rotation) : Command;
    /// <summary>
    /// kind: palisade, stone or gate. From and To: one straight line in any direction. Or a polyline (Points, at least two, every leg north,
    /// south, east or west, like a belt): planned as one line: it lays the edges it can and charges for those.
    /// </summary>
    /// <summary>
    /// 17 Nov (design), the stake trap: a strip from the tile at From to the tile at To, in one row or column, 1 to the kind's maxTiles tiles,
    /// paid per tile. Refused: unknown_kind, bad_shape, too_long, out_of_map, blocked, cliff, rock, forest, enemy_in_the_way, too_far, not_enough_*.
    /// Out of the hero's range from rules 25 he walks to it (walk_to_build), as for a building.
    /// 18 Nov, rules 37: a row with blocked tiles lays the free ones as one trap per stretch and skips the rest (Result.LineTiles says each
    /// tile's status: "new" or why it is skipped: rock, forest, blocked, cliff, trap_here, building_here, belt_in_the_way, enemy_in_the_way,
    /// too_far...); refused only when no tile is free, with the first tile's reason, RefusedAt on it.
    /// </summary>
    public record PlaceTrap(string Kind, Vec2 From, Vec2 To) : Command
    {
        /// <summary>
        /// 18 Nov (Yassine: "I should be able to see the arrow and turn them"): where the stakes point, 0 north, 1 east, 2 south, 3 west. Null:
        /// square to the row, away from the base. Only the look: a trap hurts an enemy on foot crossing it from any side.
        /// </summary>
        [field: SaveAdded(19)] public int? Facing { get; init; }
    }
    /// <summary>17 Nov, the lever: the hero walks to it and pulls it (a pulled one goes back up). A move of his own stops the walk. Refused: not_a_lever, hero_dead.</summary>
    public record PullLever(int LeverId) : Command;
    /// <summary>17 Nov: the rope from a lever to a switch (a switch has one lever: a new rope replaces the old). Refused: not_a_lever, not_a_switch.</summary>
    public record LinkLever(int LeverId, int SwitchId) : Command;
    /// <summary>17 Nov: the switch's rope taken off (it then sends to its resting exit). Refused: not_a_switch.</summary>
    public record UnlinkLever(int SwitchId) : Command;
    /// <summary>17 Nov, rules 32: opens a closed belt gate, closes an open one; from anywhere, at once. Refused: not_a_gate.</summary>
    public record FlipGate(int Id) : Command;
    /// <summary>17 Nov, rules 32: the item a belt filter turns out of its yellow arrow side (null or empty: none, a plain belt). Refused: not_a_filter, unknown_kind (no such item).</summary>
    public record SetFilter(int Id, string Item) : Command;
    public record PlaceWall(Vec2 From, Vec2 To, string Kind) : Command
    {
        public PlaceWall(IReadOnlyList<Vec2> points, string kind) : this(points[0], points[points.Count - 1], kind) { Points = points; }
        /// <summary>For reading a command log: both forms have the same fields there.</summary>
        [Newtonsoft.Json.JsonConstructor]
        public PlaceWall(Vec2 from, Vec2 to, string kind, IReadOnlyList<Vec2> points) : this(from, to, kind) { Points = points; }
        /// <summary>The polyline, or null for the two point form.</summary>
        public IReadOnlyList<Vec2> Points { get; init; }
    }
    /// <summary>Tutorial only: leave it now. State.Tutorial.WantsRealGame then asks the screen for the first map.</summary>
    public record SkipTutorial() : Command;
    /// <summary>The guided step's button (12 Nov), by its label: passes a buttonPressed step. Never refused by the guided gate; refused off such a step.</summary>
    public record TutorialButton(string Label) : Command;
    /// <summary>The player opened a building's card (12 Nov, the guided start's "selected" steps). Changes nothing else; never refused. Send it only while State.Tutorial.Active.</summary>
    public record SelectBuilding(int Id) : Command;
    /// <summary>Tutorial only: the last step's button. Same answer as SkipTutorial, once the tutorial is done or from any step.</summary>
    public record StartRealGame() : Command;
    /// <summary>Dismantle: refunds the full cost and anything inside to the pile. On a ruin: refunds half the cost. On a tree (a node id): the tree is gone, nothing back, its tile free at once; not_removable for any other node.</summary>
    public record Remove(int Id) : Command;
    /// <summary>Takes back a wall upgrade (Walls: UpgradedFrom at 0 or more): the old kind stands there again with the same share of its health, and the price paid comes back. no_target for any other wall.</summary>
    public record UndoWallUpgrade(int Id) : Command;
    /// <summary>12 Nov: calls off a take down under way (the screen's Undo); it stays as it was. not_coming_down when nothing is on its way down there.</summary>
    public record CancelTakeDown(int Id) : Command;
    /// <summary>
    /// 12 Nov: belt rule 2 from this tick. Written by Resume into the log of a game begun before the rule, at the tick it is resumed: the belts laid
    /// before keep the joins they have (World.FreezeBeltJoins), every belt laid after takes only from the side it was drawn from.
    /// </summary>
    public record BeltRuleTwo() : Command;
    /// <summary>14 Nov: this game plays by today's rules from this tick (World.RulesNow): written into the log of a game begun under older ones when it is resumed.</summary>
    public record RulesUp() : Command;
    /// <summary>Mends a damaged wall whole at once from the pile: Cost says the price (Check and Apply). Pile short: not_enough_item and Missing, item name to what lacks. Whole: not_damaged.</summary>
    public record RepairWall(int Id) : Command;
    /// <summary>
    /// 18 Nov (Yassine: "I can't repair buildings"): mends a hurt building (a tower, maker, gatherer, store, belt block or the base) whole at once,
    /// for the share of health it lacks times what it cost in all (rules 93: World.Worth, its price and every ladder step it took; before,
    /// its kind's repairShare of its build price). Cost and Pays say the price. Refused: no_target,
    /// not_damaged, wrecked (a ruin is rebuilt instead), busy, too_far words, not_enough_*.
    /// </summary>
    public record RepairBuilding(int Id) : Command;
    /// <summary>18 Nov, rules 40: builds a wall ruin (its id, the fallen piece's) up again where it lies, for its kind's ruin price. Remove(Id) takes a ruin away.</summary>
    public record RestoreWall(int Id) : Command;
    /// <summary>
    /// 19 Nov night: turns this wall piece and its neighbours along the same straight wall, a gate's width in all (further along first, then
    /// back), into that wall's own gate, each keeping its health share, for the gate's price. Check: Plan the pieces, Cost, Reason. Refused:
    /// no_target, already_a_gate, no_gate_for_this_wall, locked_*, too_short (fewer straight pieces of that kind, a ruin or a corner in the
    /// way), busy, too_far, not_enough_*.
    /// </summary>
    public record MakeGate(int WallId) : Command;
    /// <summary>19 Nov night: turns a gate (this piece and its gate neighbours, a gate's width) back into its wall, free. Refused: no_target, not_a_gate, busy.</summary>
    public record GateToWall(int GateId) : Command;
    /// <summary>Puts a ruin (a building the Hollow destroyed) back up on the spot for half its cost. Reasons no_target, not_a_ruin, not_enough_x.</summary>
    public record Rebuild(int Id) : Command;
    /// <summary>Moves a building to a new place and rotation, for free; its hoppers, stock and level stay. Check(MoveBuilding) for the ghost.</summary>
    public record MoveBuilding(int Id, Vec2 Pos, int Rotation) : Command;
    /// <summary>
    /// 15 Nov (ui's MoveGroup, 556bff6): buildings and belt tiles picked up together, for free. Turns quarter turns clockwise inside the box (its lower
    /// left tile BoxX, BoxY and size in tiles before the move; Blueprint.Turned's rule), then a shift of Dx, Dy tiles. Ids, stock and items on the belts
    /// stay. All or nothing: refused with the first reason (no_target, not_movable, wrecked, busy, bridge, too_far, blocked, rock, forest, cliff...).
    /// Walls are never moved.
    /// </summary>
    public record MoveGroup(List<int> BuildingIds, List<int> BeltIds, int Dx, int Dy, int Turns, int BoxX, int BoxY, int BoxW, int BoxH) : Command;
    /// <summary>
    /// The next step of a building's upgrade ladder (its row's "tiers": a plank tier, the stone step, the iron step), paid from the pile; on a
    /// wall or gate piece, the next kind of its chain. Refused: no_target, unknown_kind (no ladder for this kind), wrecked, busy, at the top
    /// (already_stone when it is stone, top_level when iron, top_tier else), locked_<level>, too far (a step that keeps the material is
    /// built by the hero), no_stone or not_enough_<item>. Cost and Pays say the price.
    /// </summary>
    public record UpgradeBuilding(int Id) : Command;
    /// <summary>19 Nov night (the Range): zero a tower's counters (Id 0: every tower's).</summary>
    public record ResetTowerCounters(int Id) : Command;
    /// <summary>19 Nov night (the Range, a map with "endlessAmmo"): the ammo this tower fires from now on, kept full. Item an item it takes.</summary>
    public record SetTowerAmmo(int Id, string Item) : Command;
    public record SetTargetRule(int Id, TargetRule Rule) : Command;
    /// <summary>11 Nov: stop or restart a producing building (camp, mine, maker, barracks, unloader). Paused it takes no input and starts no batch; one under way finishes. Building.Paused, stall "paused".</summary>
    public record SetPaused(int BuildingId, bool Paused) : Command;
    /// <summary>The item an unloader takes from the pile, an index into the items; -1 clears it. The building row's UnloaderItem shows it. no_target for any other building.</summary>
    public record SetUnloaderItem(int Id, int Item) : Command;
    public record SetRally(int BarracksId, Vec2 Pos) : Command;
    public record HeroMove(Vec2 Pos) : Command;
    public record HeroGather(int NodeId) : Command;
    public record HeroLoad(int StorehouseId, string Item) : Command;
    /// <summary>Into a tower, the Hearthfire, a barracks, a refiner or a storehouse.</summary>
    public record HeroUnload(int TargetId) : Command;
    public record HeroToggleWeapon() : Command;
    /// <summary>
    /// Walk in this direction at his speed while held (a phone stick). HeroSteer(zero) or any other hero command clears it.
    /// It stops gathering, loading and unloading like HeroMove; walls stop him, gates do not. Does nothing while he is dead.
    /// </summary>
    public record HeroSteer(Vec2 Direction) : Command;
    /// <summary>Spends the next level's wood from the pile: more unit room and more light. Reasons not_enough_wood, max_level.</summary>
    public record GrowHearthfire() : Command;
    public record HeroCallUnits(float Radius) : Command;
    public record HeroReleaseUnits() : Command;
    /// <summary>11 Nov: after 3 seconds the hero stands at the Hearthfire, cargo kept, whatever he was doing (State Hero.RecallIn counts down). Dead, he respawns there now. Again while it counts: already_recalling.</summary>
    public record RecallHero() : Command;
    /// <summary>11 Nov: these units leave for good (event UnitDismissed, no death). Answered per id in Result.PerUnit, like MoveUnits.</summary>
    public record DismissUnit(List<int> Ids) : Command;
    /// <summary>
    /// "Focus first" (11 Nov): which enemies these shoot before the others. Ids are unit ids (the hero's own unit id included) and tower building ids.
    /// Rule: "nearest", "boss", "flyers", "ranged", "lowest_hp", or an enemy kind name ("kind:" in front is also taken); null or "" clears it back to
    /// the holder's own rule. A holder shoots a matching enemy in range first and the nearest one when none is. Kept until changed, saved with the game.
    /// </summary>
    public record SetFocus(List<int> Ids, string Rule) : Command;
    /// <summary>Box selection (8 Nov evening): these units follow the hero. Result.PerUnit answers for each id; Ok when at least one follows.</summary>
    public record CallUnits(List<int> Ids) : Command;
    /// <summary>The ember tree (8 Nov evening): spend one ember on this technology. Reasons unknown_kind, already, locked, no_ember.</summary>
    public record Research(string Id) : Command;
    /// <summary>Box selection: these units walk to pos and stand there, a little apart, no longer following. Result.PerUnit answers for each id.</summary>
    public record MoveUnits(List<int> Ids, Vec2 Pos) : Command;
    /// <summary>
    /// 10 Nov: these units, the hero (State.Hero.Id) and towers (building ids) attack this enemy. Units and the hero walk to their range of it and
    /// keep at it until it dies, then stand; a tower shoots it whenever it is in range. Result.PerUnit answers per id: no_target (no such unit,
    /// tower or enemy), hero_dead, cannot_hit_air (a flyer and a unit or tower that only hits the ground). Any later order replaces it.
    /// </summary>
    public record AttackTarget(List<int> Ids, int EnemyId) : Command;
    /// <summary>
    /// 10 Nov, A then a click: these units and the hero walk to pos, a little apart as MoveUnits, and fight any enemy that comes within their range
    /// plus a little on the way (World.AttackMoveSight), then walk on. Result.PerUnit per id: no_target, hero_dead; the place: blocked.
    /// </summary>
    public record AttackMove(List<int> Ids, Vec2 Pos) : Command;
    /// <summary>Box selection of ruins (9 Nov): rebuild each at its rebuild price, in order while the pile pays. Result.PerUnit answers per id (null when rebuilt); Ok when one is.</summary>
    public record RebuildAll(List<int> Ids) : Command;
    /// <summary>0 pause, 1, 2, 3. Stored for the screen; Tick() always advances one tick.</summary>
    public record SetSpeed(int Speed) : Command;

    // Admin commands (CONTRACT.md section 4): real commands so the admin panel, a bot or a test can use them. They respect the ring.
    /// <summary>riftIndex -1 means every open rift. count per rift. Works day or night.</summary>
    public record DebugSpawnEnemy(string Kind, int RiftIndex, int Count) : Command;
    /// <summary>Admin: Count enemies of Kind on the nearest open ground to Pos, each starting at Hp01 of its full health (1 full). Spared by daylight like any admin spawn.</summary>
    public record DebugSpawnEnemyAt(string Kind, Vec2 Pos, int Count, float Hp01) : Command;
    public record DebugSpawnUnit(string Kind, Vec2 Pos, int Count) : Command;
    /// <summary>Into the pile.</summary>
    public record DebugGive(string Item, int Count) : Command;
    /// <summary>
    /// 26 Nov (FTT-156, for the storehouse look's proof scene): Count of Item into the storehouse Id's own stock, through the rules' one store door
    /// (World.StoreMove, so the pile follows). Refused wrong_item when it holds another kind, target_full past its step's most, not_a_storehouse
    /// for anything that keeps no stock of its own. All or nothing.
    /// </summary>
    public record DebugFillStore(int Id, string Item, int Count) : Command;
    /// <summary>Moves what every tower of a kind holds onto this ammo, up to its store (half of it with Mix). Result.Id: how many towers.</summary>
    public record DebugFeed(string Kind, string Item, bool Mix) : Command;
    /// <summary>Sets the core's level at once, its bill opened fresh.</summary>
    public record DebugSetCoreLevel(int Level) : Command;
    /// <summary>Day, Dusk or Night: jump there now.</summary>
    public record DebugSetPhase(string Phase) : Command;
    /// <summary>A season name from seasons.json (Summer, Winter), any case.</summary>
    public record DebugSetSeason(string Season) : Command;
    /// <summary>Kill every enemy and go to the next dawn.</summary>
    public record DebugSkipNight() : Command;
    /// <summary>9 Nov: while on, the pile never drops (every spend is logged and put back). For the belt test bed.</summary>
    public record EndlessPile(bool On) : Command;
    /// <summary>The Hearthfire cannot go out.</summary>
    public record DebugFireImmortal(bool On) : Command;
    /// <summary>FTT-365: does nothing now that the fog is retired; kept while the admin panel and proof scenes send it.</summary>
    public record DebugRevealAll(bool On) : Command;
    /// <summary>Kills every enemy except the rift guards.</summary>
    public record DebugKillAllEnemies() : Command;
    /// <summary>11 Nov night, the parade check: a hit of Amount points on anything with an id (enemy, unit, building, wall, belt, junction), through the normal path, with its Hit event. no_target when it is gone.</summary>
    public record DebugHit(int Id, float Amount) : Command;
    /// <summary>11 Nov night, the parade check: a sure death for anything with an id, as if hit for all it has left; it dies the normal death next step. no_target when it is gone.</summary>
    public record DebugKill(int Id) : Command;
    /// <summary>19 Nov night: a guided game jumps to the step with this id (tutorial.json steps[].id). Refused: no_target (no guided game, no such step).</summary>
    public record DebugTutorialStep(string Step) : Command;
    /// <summary>13 Nov (world's parade): sets a unit on fire for Seconds, losing DamagePerSecond as a dragon's breath would (0: it burns without harm). CaughtFire is raised when it was not burning.</summary>
    public record DebugBurnUnit(int Id, float Seconds, float DamagePerSecond = 0) : Command;
    public record DebugHeroGodMode(bool On) : Command;
    /// <summary>Every tower full of its first feed.</summary>
    public record DebugFillHoppers() : Command;
    /// <summary>
    /// 19 Nov night (content's style base runs): every tower that takes this item is topped up with it, once a second, all night; null or "" off.
    /// Refused: unknown_kind for an item content does not have.
    /// </summary>
    public record DebugKeepHoppers(string Item) : Command;
    /// <summary>
    /// 19 Nov night (content's style base runs, design: the hero present and fighting): the hero keeps within Radius metres of Pos, bow in hand,
    /// shooting what comes in reach by Focus (a SetFocus word or kind; null keeps his own); when he is pushed or lured out he walks back. Radius 0 off.
    /// Refused: bad_shape (radius below 0), unknown_kind.
    /// </summary>
    public record DebugHeroGuard(Vec2 Pos, float Radius, string Focus) : Command;
    /// <summary>Removes every belt piece joined end to end with this one, up to the buildings, splitters or open ends at both ends; same refund as Remove.</summary>
    public record RemoveBeltRun(int Id) : Command;
    /// <summary>Enemies a minute of one kind, 0 to 120, evenly over time and across the open rifts, day and night, on top of the map's own waves.</summary>
    public record DebugSetSpawnRate(string Kind, float PerMinute) : Command;
    /// <summary>Admin: the keep-spawning rates come out as one batch every this many seconds, 1 to 60.</summary>
    public record DebugSetSpawnBatch(float Seconds) : Command;
    /// <summary>Admin wave size on every map: multiplies every night's enemy counts (and the dusk preview) and the live spawn rates. 1 is normal, 0 to 10.</summary>
    public record DebugWaveMultiplier(float Multiplier) : Command;
    /// <summary>
    /// Admin "Next night" (16 Nov): the coming night's whole count of one enemy kind, over all its open rifts, in place of the map's and the nights
    /// file's (groups, spacing and bosses stay). 0 takes the kind out; a kind the night lacks comes in. Logged like every command, so a replay stays true.
    /// Refused: unknown_kind, bad_shape (count outside 0 to 5000), no_night_coming (the last night has begun).
    /// </summary>
    public record DebugSetNextNight(string Enemy, int Count) : Command;
    /// <summary>
    /// 16 Nov, his wave tuning (play a night, read the result, change the wave, play it again): on, the game keeps its state at each dusk, gives a
    /// NightResult at each dawn and on defeat, and a defeat at night does not end the game: it waits for RetryNight. Off: a game as usual.
    /// </summary>
    public record NightTrials(bool On) : Command;
    /// <summary>
    /// 16 Nov: back to the dusk of the night under way (or of the night just ended or lost), the wave given put in place of that night's (a night row
    /// as a map's waves.nights holds it, byRift and bosses; null or empty: the same wave), and the night starts again. What was built by day is as it
    /// was at that dusk. Refused: no_night_to_retry (night trials off, or no dusk kept for it), bad_wave.
    /// </summary>
    public record RetryNight(string Wave) : Command;
    /// <summary>16 Nov: a night not yet begun gets this wave (a night row as in a map's waves.nights). Refused: night_started (use RetryNight), bad_wave.</summary>
    public record SetNightWave(int Night, string Wave) : Command;
    /// <summary>
    /// 17 Nov (design, his wave balancing): go to night Night. The game kept at that night's dusk comes back (any night this game has reached,
    /// earlier or later in its run) and the night starts; or, when this game has not begun that night yet (a save loaded at its dusk, a new game
    /// for night 0), it plays on into it. Night trials go on. Waves: the map's waves.nights as a JSON array; each row for Night or later replaces
    /// that night's wave (null or empty: the waves as they are). PlayedBefore: attempts of this night played in another run, so the count goes on.
    /// Refused: no_dusk_kept (State.KeptDusks lists the nights that can be gone to), bad_wave.
    /// </summary>
    public record GotoNight(int Night, string Waves, int PlayedBefore) : Command;
    /// <summary>Admin: the build circle around the hero, in tiles, 0 to 200. 0 is off: anything is placed and taken down anywhere.</summary>
    public record DebugBuildRadius(float Tiles) : Command;

    /// <summary>How a tower or unit picks its target. Same numbers as the Core rule.</summary>
    /// <summary>
    /// A tower's target mode (8 Nov evening): First (closest to the core along its road, the default), HighestHp, LowestHp, FlyersFirst (any flyer
    /// in range before the rest), Nearest (to the tower). ClosestToHearthfire, Strongest and Weakest are the old names of the first three.
    /// </summary>
    public enum TargetRule : byte { ClosestToHearthfire = 0, Strongest = 1, Weakest = 2, FlyersFirst = 3, Nearest = 4, First = 0, HighestHp = 1, LowestHp = 2 }

    /// <summary>The answer to Apply or Check. Reason is a short stable string the UI can show.</summary>
    /// <summary>12 Nov: what a building kind costs now, for the build bar: null Short when the pile pays it, else the first short reason; what it would take (raw and the refined that stands in); what it lacks.</summary>
    public sealed class BuildBill
    {
        public string Short;
        public IReadOnlyDictionary<string, int> Pays, Missing;
    }

    public sealed partial class Result
    {
        public bool Ok { get; private set; }
        public string Reason { get; private set; }
        /// <summary>What a successful Remove gave back to the pile, item name to count. Null otherwise.</summary>
        public IReadOnlyDictionary<string, int> Refund { get; }
        /// <summary>The id of the thing just made (first belt piece for a belt, first wall piece for a wall), or 0.</summary>
        public int Id { get; }
        /// <summary>
        /// PlaceWall (Check and Apply, also when refused): the line in order from its start, one entry per stretch: a wall piece, a gate over
        /// a belt (Gate), or a building it skips (Status SkippedBuilding, BuildingId). A Blocked entry carries its Reason and is skipped: the
        /// others are laid. The line is refused only when none can be, or when its shape is wrong.
        /// The list is reused by the next PlaceWall: copy it to keep it. Null for other commands.
        /// </summary>
        public IReadOnlyList<WallPiece> Plan { get; internal set; }
        /// <summary>PlaceWall: what the pieces to lay cost, item name to count; when none can be laid, what the line would have cost. Null otherwise.</summary>
        public IReadOnlyDictionary<string, int> Cost { get; internal set; }
        /// <summary>PlaceSplitter and PlaceBuilding (Check and Apply): the links the piece makes where it goes, for the ghost to light; for a building, the belts that connect. Reused: copy to keep.</summary>
        public IReadOnlyList<PieceLink> Links { get; internal set; }
        /// <summary>PlaceBuilding of an extractor working a circle (Check and Apply): the nodes of its kind with something left in its workRadius (the count behind no_node).</summary>
        public int InReach { get; internal set; }
        /// <summary>PlaceBeltPiece (Check and Apply, also when refused): the tiles it adds (IsNew) and the existing ones whose look changes, in their final look. Reused: copy to keep.</summary>
        public IReadOnlyList<BeltTile> Tiles { get; internal set; }
        /// <summary>PlaceBelt and PlaceBeltPiece (Check and Apply): the belt as laid, snapped, first point to last in the way items flow. Null otherwise.</summary>
        public IReadOnlyList<Vec2> Points { get; internal set; }
        /// <summary>PlaceBelt and PlaceBeltPiece: the ends made it flow against the way it was drawn, so Points runs from the drag's end to its start.</summary>
        public bool Reversed { get; internal set; }
        /// <summary>PlaceBuilding of a merge on a belt: the rotation it takes, -1 off a belt. Turned: not the one asked, which could not fit.</summary>
        public int Rotation { get; internal set; } = -1;
        public bool Turned { get; internal set; }
        /// <summary>PlaceBuilding (12 Nov): it goes onto a belt (a merge on a belt, or a building taking the place of belt tiles), as asked or turned.</summary>
        public bool Spliced { get; internal set; }
        /// <summary>PlaceBuilding refused locked_N for an ore in reach (12 Nov): that ore's item (coal), for "Coal opens at core level 3". Null otherwise.</summary>
        public string LockedItem { get; internal set; }
        /// <summary>PlaceBuilding (Check and Apply): the belt pieces under the footprint it takes the place of (Apply refunds them in Refund). 0 otherwise.</summary>
        public int Replaced { get; internal set; }
        /// <summary>PlaceWall (Check and Apply): the pieces of the line that upgrade a weaker wall in place (Status Upgrade); Cost covers them. 0 otherwise.</summary>
        public int Upgraded { get; internal set; }
        /// <summary>
        /// PlaceBuilding (20 Nov, rules 92; Check and Apply, also when refused for the pile): the footprint covers a ramp tile, so Pays and
        /// Missing are at the slope price (Sim.PriceScale: the content's surcharge, each material rounded up). False on flat ground.
        /// </summary>
        public bool OnSlope { get; internal set; }
        /// <summary>GrowHearthfire and PlaceBuilding (12 Nov) refused for the pile: what it lacks, item name to count. Null otherwise.</summary>
        public IReadOnlyDictionary<string, int> Missing { get; internal set; }
        /// <summary>PlaceBelt: laid, but it ends against a running belt's flank and stops there: it needs a merge on that tile.</summary>
        public bool EndsBesideBelt { get; internal set; }
        /// <summary>Done, but worth saying (9 Nov): belt_item_not_taken_<item> when a building spliced onto a belt line does not take what the line carries.</summary>
        public string Warning { get; internal set; }
        /// <summary>
        /// PlaceBuilding of an extractor whose nodes grow back (a lumber camp), Check and Apply: how many in reach keep it working for ever (its cut
        /// rate over one node's regrowth this season: 4 trees for a camp in summer). 0 when nothing grows back now or for other commands.
        /// Fewer in reach than this: Warning few_trees.
        /// </summary>
        public int Needed { get; internal set; }
        /// <summary>PlaceBelt: the line ran past the build circle: Points is only the stretch inside it, which is all that is laid.</summary>
        public bool CutAtCircle { get; internal set; }
        /// <summary>PlaceBelt (Check and Apply, also when it is refused for no_cross or the price): the tiles that ride over a belt, in order along the line. Empty otherwise.</summary>
        public IReadOnlyList<Vec2> Bridges { get; internal set; } = new Vec2[0];
        /// <summary>PlaceBelt: what all of Bridges cost together, item name to count. Null when there are none.</summary>
        public IReadOnlyDictionary<string, int> BridgeCost { get; internal set; }
        /// <summary>PlaceBelt refused with no_cross: the tile that cannot be crossed, for the red mark. Null otherwise.</summary>
        public Vec2? CrossAt { get; internal set; }
        /// <summary>
        /// Refused where (12 Nov), for the screen to point at (and, with Warning output_blocked, what a placed maker's front faces): PlaceBelt, the tile (the tree, the cliff, the building in the way); PlaceBuilding
        /// "blocked", what stands in the way (a building, a node, a wall or belt tile). Null when the whole thing is the reason (shape, pile).
        /// </summary>
        public Vec2? RefusedAt { get; internal set; }
        /// <summary>23 Nov: a refused PlaceBuilding or PlaceBelt: everything in its way, each with its kind, id and spot (Sim.PlacementBlockers, BeltBlockers). Null when it was not refused.</summary>
        public IReadOnlyList<Blocker> Blockers { get; internal set; }
        /// <summary>
        /// 13 Nov evening, PlaceBelt (Check and Apply): every tile of the line as drawn, in order, with its status: "new", "replace" (a belt is
        /// there and the line takes its place), "bridge" (it rides straight over a belt), or the refusal code of a tile that cannot hold the belt
        /// (forest, cliff, rock, blocked, no_cross...). Apply lays the line up to the tile before the first refused one. Null otherwise.
        /// </summary>
        public IReadOnlyList<LineTile> LineTiles { get; internal set; }
        /// <summary>PlaceBelt: the centre of the last tile laid (Apply) or that would be laid (Check), when the line stops short of its end. Null when it is laid whole.</summary>
        public Vec2? LaidUpTo { get; internal set; }
        /// <summary>CallUnits, MoveUnits, AttackTarget and AttackMove: one answer per id asked, in order (Reason null: that unit takes the order). Null for other commands.</summary>
        public IReadOnlyList<UnitAnswer> PerUnit { get; internal set; }
        /// <summary>PlaceBuilding, PlaceWall and RepairWall: what it will take from the pile, item name to count, with planks standing in for the wood the pile lacks (8 Nov evening). Null otherwise.</summary>
        public IReadOnlyDictionary<string, int> Pays { get; internal set; }

        public Result(bool ok, string reason, IReadOnlyDictionary<string, int> refund = null, int id = 0)
        {
            Ok = ok; Reason = reason; Refund = refund; Id = id;
        }

        public static readonly Result Success = new Result(true, null);
        public static readonly Result Unchecked = new Result(true, "unchecked");
        public static Result Fail(string reason) => new Result(false, reason);
        /// <summary>
        /// 12 Nov: this answer refused for another reason, every field the ghost reads kept (a guided step's refusal still says the trees in
        /// reach, the links, the belt's tiles). Copies the lists by reference: they are the same reused lists as the answer's.
        /// </summary>
        internal Result Copy() => (Result)MemberwiseClone();
        internal Result Refused(string reason) { var r = (Result)MemberwiseClone(); r.Ok = false; r.Reason = reason; return r; }
        public static Result Made(int id) => new Result(true, null, null, id);
        public override string ToString() => Ok ? (Reason == null ? "ok" : "ok " + Reason) : Reason;
    }

    /// <summary>One unit's answer to a group order: Reason null when it takes it, no_target for an id that is no living unit of yours or the hero himself.</summary>
    public struct UnitAnswer { public int Id; public string Reason; }

    /// <summary>One tile of a drawn belt line (Result.LineTiles): its centre and "new", "replace", "bridge" or a refusal code.</summary>
    public struct LineTile { public Vec2 Pos; public string Status; }

    public static partial class Reasons
    {
        public const string Blocked = "blocked";
        /// <summary>A building's footprint covers a belt tile (9 Nov): the player takes the belt down first.</summary>
        public const string BeltInTheWay = "belt_in_the_way";
        public const string NotANode = "not_a_node";
        public const string NightNoBuild = "night_no_build";
        public const string StackFull = "stack_full";
        /// <summary>HeroGather on a node with nothing left to take (12 Nov).</summary>
        public const string NothingLeft = "nothing_left";
        /// <summary>
        /// The guided start (12 Nov): anything the step does not show (guided_step). guided_spot is no longer returned (a guided step takes its kinds
        /// anywhere the normal game does); the name stays so older screens still build.
        /// </summary>
        public const string GuidedSpot = "guided_spot", GuidedStep = "guided_step";
        /// <summary>Result.Warning on a lumber camp placed with fewer trees in reach than keep it cutting for ever (Result.Needed); it is still placed.</summary>
        public const string FewTrees = "few_trees";
        /// <summary>RouteBelt (12 Nov): the two are already joined by a belt; nothing to lay.</summary>
        public const string AlreadyLinked = "already_linked";
        /// <summary>RouteBelt (13 Nov): the two touch with no tile between them for a belt (a maker's front flush against the fire); they are not linked.</summary>
        public const string NoRoom = "no_room";
        /// <summary>RouteBelt (13 Nov): the maker's output is taken and no junction on any of its belts, standing or new, has a free side with a way to the target.</summary>
        public const string NoBranch = "no_branch";
        /// <summary>Result.Warning on an extractor placed with no free cell beside it for a belt (trees all round): still placed, its goods cannot leave yet.</summary>
        public const string BoxedIn = "boxed_in";
        /// <summary>Result.Warning (13 Nov) on a maker placed with every side it gives on against a building or ground no belt takes: still placed; RefusedAt says what it faces.</summary>
        public const string OutputBlocked = "output_blocked";
        public const string WrongItem = "wrong_item";
        public const string BadShape = "bad_shape";
        public const string UnknownKind = "unknown_kind";
        /// <summary>17 Nov: the building is at its top level already (UpgradeBuilding).</summary>
        public const string TopLevel = "top_level";
        /// <summary>19 Nov night (UpgradeTower): no tier left above this tower's; it is no tower with tiers.</summary>
        public const string TopTier = "top_tier", NotATower = "not_a_tower";
        public const string NotEndlessAmmo = "not_endless_ammo", NotItsAmmo = "not_its_ammo";
        public const string CannotPause = "cannot_pause";
        public const string AlreadyRecalling = "already_recalling";   // SetPaused on a building that does not produce (a tower, a wall, the core)
        /// <summary>The core's level is too low for this building, wall, item or upgrade.</summary>
        public const string Locked = "locked";
        /// <summary>18 Nov, the ember tree: a row it requires (or the side picked in a fork it needs) is not bought yet.</summary>
        public const string NeedsFirst = "needs_first";
        /// <summary>18 Nov: a belt drawn onto a wall tile of the base (a building with doors): "The base has no door here: use one of its doors".</summary>
        public const string NoDoor = "no_door", BeltMeetsNoPort = "belt_meets_no_port";   // 27 Nov, rules 150 (FTT-406): a belt meeting a building off its one entry or exit tile
        /// <summary>18 Nov, rules 37, a stake trap tile skipped or refused: a trap is already there, a building stands there.</summary>
        public const string TrapHere = "trap_here", BuildingHere = "building_here";
        public const string EnemyInTheWay = "enemy_in_the_way";
        /// <summary>The reason a locked thing gives: locked_2 when it opens at core level 2.</summary>
        public static string LockedAt(int level) => Locked + "_" + level;
        /// <summary>20 Nov, rules 92: a building over a ramp before its slope item's level: slope_needs_&lt;item&gt;_&lt;level&gt; (slope_needs_stone_2).</summary>
        public static string SlopeNeeds(string item, int level) => "slope_needs_" + item + "_" + level;
        /// <summary>It takes this item, but has no room for it now.</summary>
        public const string TargetFull = "target_full";
        public const string NotRemovable = "not_removable";
        public const string HeroDead = "hero_dead";
        public const string StackEmpty = "stack_empty";
        public const string NotAStorehouse = "not_a_storehouse";
        public const string NoTarget = "no_target";
        public const string AlreadyComingDown = "already_coming_down", NotComingDown = "not_coming_down";
        public const string RunOver = "run_over";
        public const string Unchecked = "unchecked";
        public const string MaxLevel = "max_level";
        public const string NotARuin = "not_a_ruin";
        public const string UnderAttack = "under_attack";
        public const string NotDamaged = "not_damaged", FireNoMend = "fire_cannot_be_mended";   // FireNoMend: 23 Nov, rules 105 (Yassine: "We can't mend the fire ... once it takes dmg, it's forever"), a repair on the fire
        public const string NoStore = "no_store";
        /// <summary>Outside every build circle: the hero's and those of the outposts.</summary>
        public const string TooFar = "too_far";
        /// <summary>14 Nov: inside the day's circle but outside the hero's small circle at night (hero.json nightBuildRadius, the bow's range).</summary>
        public const string TooFarAtNight = "too_far_at_night", NightWalls = "night_walls";   // NightWalls, rules 116: no wall mended or put back at night
        /// <summary>14 Nov: the same on a winter day (the small circle holds in winter, hero.json winterBuildRadius).</summary>
        public const string TooFarInWinter = "too_far_in_winter";
        /// <summary>17 Nov, rules 25: with Ok: out of the hero's range, the order is queued and he walks to it (State.BuildQueue).</summary>
        public const string WalkToBuild = "walk_to_build";
        /// <summary>14 Nov: the deposit in reach already has Tables.MinesPerDeposit mines (4), and no other in reach has room.</summary>
        public const string DepositFull = "deposit_full";
        /// <summary>A frame still rising, or a thing coming down: it takes no upgrade, move, repair or items.</summary>
        public const string Busy = "busy";
        /// <summary>A belt cannot ride over this: a bend of either belt, a merge, a building, another bridge, or more than three bridge tiles in a row.</summary>
        public const string NoCross = "no_cross";
        /// <summary>A node a drill (lumber camp, mine) already stands on: the hero gathers from free nodes only.</summary>
        public const string Occupied = "occupied";
        /// <summary>A kind with a cap per map (maxPerMap: the barracks, one) that already has that many, ruins counted.</summary>
        public const string AtLimit = "at_limit";
        /// <summary>DebugSetNextNight once the last night has begun: no night is left to change.</summary>
        public const string NoNightComing = "no_night_coming";
        /// <summary>RetryNight with night trials off, or no dusk kept for that night (a game resumed from a save keeps none until its next dusk).</summary>
        public const string NoNightToRetry = "no_night_to_retry";
        /// <summary>GotoNight to a night this game has no dusk of and has not reached yet (State.KeptDusks lists those it has).</summary>
        public const string NoDuskKept = "no_dusk_kept";
        /// <summary>17 Nov: the command threw inside the sim (a bug): refused, nothing more done, the game goes on. Sim.LastCommandError says what.</summary>
        public const string InternalError = "internal_error";
        /// <summary>17 Nov: PullLever or LinkLever on something that is not a standing lever.</summary>
        public const string NotALever = "not_a_lever";
        /// <summary>17 Nov: LinkLever or UnlinkLever on something that is not a belt switch.</summary>
        public const string NotASwitch = "not_a_switch";
        /// <summary>17 Nov: FlipGate on something that is not a belt gate.</summary>
        public const string NotAGate = "not_a_gate";
        /// <summary>17 Nov: SetFilter on something that is not a belt filter.</summary>
        public const string NotAFilter = "not_a_filter";
        /// <summary>SetNightWave on the night under way.</summary>
        public const string NightStarted = "night_started";
        /// <summary>A wave given that does not read: bad JSON, or an enemy this build lacks.</summary>
        public const string BadWave = "bad_wave";
        /// <summary>Research: no ember to spend, or that technology is bought already.</summary>
        public const string NoEmber = "no_ember", Already = "already";
        /// <summary>A plain belt tile on water (take the water belt), and a water belt tile on land (only its two end tiles may stand on the shore).</summary>
        public const string Water = "water", NotWater = "not_water";
        public const string WaterBelt = "belt_water";
    }

    /// <summary>Every event type, Core and Game, in one list. SimEvent.Type holds these numbers.</summary>
    public enum EventType
    {
        BuildingPlaced = CoreEvents.BuildingPlaced,
        BuildingDestroyed = CoreEvents.BuildingDestroyed,  // Id, Kind, Other 1 when it burnt down, Pos
        ShotFired = CoreEvents.ShotFired,
        ShotAimed = CoreEvents.ShotAimed,              // Id the shooter, Kind the projectile, Other the aimed enemy, Pos where it stood: follows ShotFired
        Hit = CoreEvents.Hit,
        Died = CoreEvents.Died,                        // Id, Kind, Other 1 an enemy, 2 one of our units, 3 the hero's unit (HeroDied also fires: play one sound)
        ItemArrived = CoreEvents.ItemArrived,
        ItemProduced = CoreEvents.ItemProduced,
        UnitMade = CoreEvents.UnitMade,
        WallDestroyed = CoreEvents.WallDestroyed,      // Id wall piece, Kind its wall kind, Other 1 when it burnt down, Pos
        BeltIgnited = CoreEvents.BeltIgnited,  // Id belt piece
        BuildingDamaged = CoreEvents.BuildingDamaged,  // Id building, Amount taken since the last one (at most one per second per building)
        BeltDestroyed = CoreEvents.BeltDestroyed,      // Id belt piece or splitter, Kind 0 belt piece, 1 splitter, Other 1 a bridge tile; items on it are lost
        TowerFrozen = CoreEvents.TowerFrozen,          // Id tower, Amount seconds it stays frozen (it does not shoot)
        SunburnStarted = CoreEvents.LightBurnStarted,  // Id enemy, Kind enemy kind: it dies within 5 s
        PileAdded = CoreEvents.PileAdded,              // Id where the items came from (building, belt piece, splitter, wall, ruin, the hero's unit id, or 0), Kind item, Other count, Pos that place
        PileSpent = CoreEvents.PileSpent,              // Id where they went (the new building, belt, wall, the Hearthfire, the hero's unit id, or 0), Kind item, Other count, Pos that place
        NodeDry = CoreEvents.NodeEmptied,              // Id node, Kind item, Other who emptied it (a drill or the hero's unit id), Pos node
        Bounced = CoreEvents.Bounced, PassedThrough = CoreEvents.PassedThrough, StockEaten = CoreEvents.StockEaten, RaidHeading = CoreEvents.RaidHeading, DrumBeat = CoreEvents.DrumBeat, ShotZapped = CoreEvents.ShotZapped,   // ShotZapped: a tower zapped an enemy stone or meteor out of the air (Id the tower, Kind the projectile, Other the thrower, Pos where); StockEaten, RaidHeading: the hoard rat eats, the rat comes; DrumBeat: the war drum sounds (CoreEvents says the fields); Id target, Kind projectile kind, Other the shooter, Pos: a hit that did no damage (immune, armoured or a shield); PassedThrough: it flew through a monster its kind cannot hurt (rules 133, hurtOnlyBy: the wraith)
        Resisted = CoreEvents.Resisted,                // Id the enemy, Kind the damage kind, Other the shooter, Amount the share taken off (0 to 1), Pos: a hit cut by a resistance or armour (14 Nov)
        EnemyLeapt = CoreEvents.EnemyLeapt,            // Id enemy, Kind its kind, Other the wall it leaps, Amount seconds in the air, Pos where it lands
        FireBreath = CoreEvents.FireBreath,            // Id the dragon, Kind facing in whole degrees (0 east, counter-clockwise), Other half angle in whole degrees, Amount cone length in metres, Pos the mouth
        CaughtFire = CoreEvents.CaughtFire,            // Id the wall piece, building, belt tile or unit, Kind 0 wall piece, 1 building, 2 belt tile, 3 unit, Other the enemy that lit it, Amount burn seconds, Pos its centre (State.Burning has it each tick)
        ChargeStarted = CoreEvents.ChargeStarted,      // Id the ox, Kind its enemy kind, Other the wall piece it runs at, Amount seconds the run takes, Pos the point it aims for (it starts where it stands)
        ChargeHit = CoreEvents.ChargeHit,              // Id the ox, Kind 1 the piece broke outright, 0 it still stands, Other the wall piece, Amount the damage, Pos where it hit
        Researched = 122,                              // Kind the technology's index in tech.json, Other the embers left: a technology bought
        Surfaced = CoreEvents.Surfaced,                // Id the swimmer, Kind its enemy kind, Pos where: it comes up out of the water onto land
        ItemLost = CoreEvents.ItemLost,                // Id where it was taken from (a belt piece or a building), Kind the item, Other the enemy, Pos there: a carrion kite's dive
        EnemyShot = CoreEvents.EnemyShot,              // Id the enemy, Kind its kind, Other the building or unit it shot, Amount the damage, Pos where it stands: a ranged enemy's arrow (the bone archer), over walls
        FireArrow = CoreEvents.FireArrow,              // Id the archer, Kind its kind, Other the building, Amount the damage, Pos the building: the bone archer's fire arrow, every fireArrowEverySeconds (10 Nov)
        ClimbStarted = CoreEvents.ClimbStarted,        // 19 Nov night, rules 61: Id the climber, Kind its kind, Other the wall piece, Amount its row, Pos where it stands
        ClimbedOn = CoreEvents.ClimbedOn,              // Id the climber, Kind its kind, Other the one stepped on, Amount that one's row, Pos the head (sound's clonk)
        ClimbTop = CoreEvents.ClimbTop,                // Id the climber, Kind its kind, Other the wall piece, Pos the wall top
        ClimbLanded = CoreEvents.ClimbLanded,          // Id the climber, Kind its kind, Other the wall piece, Pos where it lands on the far side
        ClimbBlocked = CoreEvents.ClimbBlocked,        // Id the climber, Kind its kind, Other the wall piece, Pos the top: blocked (blocksClimbers), it slides back
        Loaded = CoreEvents.Loaded,                    // 19 Nov night, rules 68: Id the thrower, Kind its kind, Other the one in its sling, Amount the flight seconds, Pos where it will land
        ThrownLanded = CoreEvents.ThrownLanded,        // Id the thrown one, Kind its kind, Other its life left (0: it dies), Amount the damage its landing dealt, Pos the landing
        // 19 Nov night (sound: nameless events stay silent): every core event has its name here; EventNamesTests checks it.
        FireArrowDraw = CoreEvents.FireArrowDraw,   // see CoreEvents.FireArrowDraw
        MeleeSwing = CoreEvents.MeleeSwing,   // see CoreEvents.MeleeSwing
        Staggered = CoreEvents.Staggered,   // see CoreEvents.Staggered
        Pierced = CoreEvents.Pierced,   // see CoreEvents.Pierced
        BoltRest = CoreEvents.BoltRest,   // see CoreEvents.BoltRest
        ShotLanding = CoreEvents.ShotLanding,   // see CoreEvents.ShotLanding
        TrapSprung = CoreEvents.TrapSprung,   // see CoreEvents.TrapSprung
        TrapGone = CoreEvents.TrapGone,   // see CoreEvents.TrapGone
        TrapBurning = CoreEvents.TrapBurning,   // see CoreEvents.TrapBurning
        TrapPushed = CoreEvents.TrapPushed,   // see CoreEvents.TrapPushed
        TrapHit = CoreEvents.TrapHit,   // see CoreEvents.TrapHit
        EnemyStruck = CoreEvents.EnemyStruck,   // see CoreEvents.EnemyStruck
        SignalChanged = CoreEvents.SignalChanged,   // see CoreEvents.SignalChanged
        TrapSprungBig = CoreEvents.TrapSprungBig,   // see CoreEvents.TrapSprungBig
        RuinRestored = CoreEvents.RuinRestored,   // see CoreEvents.RuinRestored
        RuinCleared = CoreEvents.RuinCleared,   // see CoreEvents.RuinCleared
        FuseLit = CoreEvents.FuseLit,                  // 19 Nov, rules 54: Id the exploder, Kind its kind, Amount the fuse in seconds, Pos where it stands: it reached its target
        Exploded = CoreEvents.Exploded,                // Id the exploder, Kind its kind, Amount the blast radius in metres, Pos the blast: gone this tick, no body (Died follows)
        PileFormed = CoreEvents.PileFormed,            // 19 Nov, rules 51: Id the wall piece, Kind its wall kind, Other the first climber, Amount how many press on it, Pos the spot: runners pile up and climb over (each climber raises EnemyLeapt)
        DomeUp = 68,                 // 19 Nov, rules 49: Id the enemy holding the dome (the shield husk), Kind its kind, Other how many it shelters at most, Amount the radius in metres, Pos where it stands
        DomeDown = 69,              // Id the holder, Kind its kind (-1 gone), Pos where it stood: its shield burnt or it died
        Sheltered = 70,            // Id the enemy now in a dome, Kind its kind, Other the holder, Pos where it stands (RenderSnapshot Enemies.ShelterOf)
        Unsheltered = 71,        // Id the enemy, Kind its kind (-1 gone), Other the holder, Pos where it stands: out of the dome
        ShieldBurnt = CoreEvents.ShieldBurnt,         // Id the enemy, Kind its kind, Other whose fire did it, Pos the enemy: the shield husk's shield is gone for good (Enemies.ShieldGone)
        Summoned = CoreEvents.Summoned,                // Id the necromancer, Kind the boss kind called, Other the boss's id, Amount its place in his list (1 the first), Pos where it stands; the boss also raises EnemySpawned (Other the necromancer, Amount 2: summoned, where 1 is raised from a body)
        ItemOut = CoreEvents.ItemOut,                 // Id the building, Kind the item, Other the belt piece, fork or building it went to, Pos there: the item really left (play the out hop on this, not on ItemProduced)
        TowerDry = CoreEvents.TowerDry,                // Id the tower, Kind its building kind, Other the enemy in range, Pos the tower: it would shoot but holds no ammo (at most one per 3 s per tower)
        BossSpecial = 46,          // Id the boss, Kind its kind, Other how many it raised, Amount the radius in metres, Pos the boss: the necromancer's call; each raised one also raises EnemySpawned (Other the boss, Amount 1)
        UnitThrown = CoreEvents.UnitThrown,            // Id the unit, Kind its unit kind, Other the ox, Amount metres it flew, Pos where it lands: the charge ran over it
        TreeTrampled = CoreEvents.TreeTrampled,        // Id the tree (node), Kind its item, Other the boss, Pos the tree: a walker of size 4 or more trod it down (NodeRemoved fires too; no wood)
        GroundCrushed = CoreEvents.GroundCrushed,      // Id the colossus, Kind how many units it killed, Amount the full reach in metres, Pos its centre (each dead unit raises Died this tick)
        ProjectileLanded = CoreEvents.ProjectileLanded,  // Id shooter, Kind projectile kind, Other effect ms (0 none), Amount splash radius, Pos: where it came down, hit or miss (scorch, rime)
        EnemySpawned = CoreEvents.EnemySpawned,          // Id new enemy, Kind its kind, Other the one that dropped it (the rift mother), Pos                  // Id target, Kind projectile kind, Other shooter, Pos: a hit that did no damage (immune or armour)

        HeroLoaded = 101,          // Kind item
        HeroUnloaded = 102,        // Kind item, Other target id
        TutorialFinished = 121,    // the tutorial is done or skipped
        HeroUnloadRefused = 120,   // Id hero unit, Kind item still on his back, Other target id, Amount the core level it needs (0: the target is full): he stops with it
        PhaseChanged = 103,        // Kind phase (Phase enum)
        SeasonChanged = 104,       // Kind season index
        WavePreview = 105,         // Id rift
        HeroRecalled = 124,        // Id hero unit, Pos the Hearthfire spot he now stands on (after RecallHero's 3 s, or at once when he was dead)
        TutorialStepMetAtStart = 128,  // 16 Nov: Id the step's index; that step passed on its first look, before the player did anything (State.Tutorial.MetAtStart)
        BuildingSwapped = 133,     // 17 Nov, rules 26: Id the piece (its id is kept), Kind the new kind, Other the old kind: one junction kind swapped for another in place
        BuildQueued = 130,         // 17 Nov, rules 25: Kind how many orders now wait, Pos the spot: an order out of range, the hero walks to it
        BuildQueueDone = 131,      // Id what was made (0 a repair), Kind 1 done, 0 refused at the last moment, Pos the spot: an order he came within range of
        BuildQueueDropped = 132,   // Pos the spot: an order that can no longer go (the pile, the spot taken); Sim.LastQueueDropReason says why
        NightCapped = 129,         // 16 Nov, rules 19: Id the night, Kind how many enemies were still out when it reached its cap (a finding: State.CapSurvivors lists them)
        NightEnded = 126,          // 16 Nov (night trials): Id the night, Kind its attempt (1 the first), Other 1 when lost; State.NightResult holds the rest
        RiftWoke = 144,            // 18 Nov: Id the rift, Kind the side it lies on (0 north, 1 east, 2 south, 3 west), Other its first night, Pos the rift: a sleeping rift wakes at that night's dawn
        FullMoonRose = 146,        // 19 Nov, rules 56: Kind the moon of the coming night (2 full moon, 3 blood moon), Other the night, Pos the hearthfire: at dusk, before a moon night (the howl); every monster is in its moon form that night
        EnemyLeft = 82,            // 19 Nov night (the Range): Id the enemy, Kind its kind, Other its lane, Amount 0 at its end, 1 held at a wall, Pos: gone, no death, no body
        JunkThrown = 83,           // 19 Nov night: Id the thrower, Kind the item, Other the belt piece's id, Pos where it landed
        JunkDropped = 84,          // 19 Nov night: Id the belt piece, Kind the item, Pos where it fell off an open end
        DomeCracked = 85,          // 19 Nov night: Id the holder, Kind its kind, Other the shooter, Amount the seconds, Pos: the dome is down for that long
        DomeRestored = 86,         // 19 Nov night: Id the holder, Kind its kind, Pos: the dome is whole again
        TowerUpgraded = 151,       // 19 Nov night: Id the tower, Kind its building kind, Other the tier it now stands at (1 the first), Pos the tower: UpgradeTower
        BossComing = 149,          // 19 Nov night, rules 75: Kind the boss's enemy kind, Other the night, Pos the hearthfire: at dusk before a night that brings it ("<boss> is coming"), once per boss kind
        BossArrived = 150,         // Id the boss, Kind its enemy kind, Other the cause (0 appeared by day or gathering, 1 with its wave's release at night, 2 called by the necromancer), Pos where it appeared: a boss came onto the map
        GateMade = 147,           // 19 Nov night: Id the first gate piece, Kind the gate kind, Other how many pieces, Pos the gate's middle: MakeGate turned wall into gate
        GateUnmade = 148,          // Id the first wall piece, Kind the wall kind, Other how many pieces, Pos the middle: GateToWall turned the gate back into wall
        BuildingRepaired = 145,    // 18 Nov: Id the building, Kind its kind, Amount the hit points mended, Pos it
        AdviceFired = 143,         // 18 Nov: Id the index into Sim.AdviceIds, Kind the side it comes from (0 north, 1 east, 2 south, 3 west; -1 none), Pos the place (the hearthfire when none); once a game each
        GateFlipped = 141,         // 17 Nov: Id the gate, Kind 1 now open, 0 now closed, Pos the gate
        FilterSet = 142,           // 17 Nov: Id the filter, Kind the item it now turns aside (-1: none), Pos the filter
        CommandFailed = 140,       // 17 Nov: a command threw inside the sim and was refused internal_error (Sim.LastCommandError holds the stack): log it
        LeverPullStarted = 136,    // 17 Nov: Id the lever, Amount the seconds the pull takes, Pos the lever: the hero has reached it and starts to pull
        LeverPulled = 137,         // Id the lever, Kind 1 now pulled (down), 0 back up, Pos the lever: the swing
        SwitchFlipped = 138,       // Id the switch, Kind the side items now leave by (0 north, 1 east, 2 south, 3 west), Other its lever, Pos the switch
        LeverLinked = 139,         // Id the lever (0: unlinked), Other the switch, Pos the switch: a rope tied or taken off
        TrapPlaced = 135,          // 17 Nov: Id the trap, Kind its trap kind (Tables.Traps), Other its tiles, Pos its middle (World.Traps holds it; TrapSprung, TrapGone, TrapBurning, TrapPushed, TrapHit follow in the core events)
        NightGone = 134,           // 17 Nov: Id the night, Kind its attempt, Other 1 when its dusk came back (0: this game plays on into it): GotoNight
        NightRetried = 127,        // 16 Nov: Id the night, Kind the attempt now starting: the dusk state came back, the night starts again
        UnitDismissed = 125,       // Id the unit, Kind its unit kind, Pos where it stood: sent away by DismissUnit (no Died event)
        RiftChosen = 123,          // Id the rift's index in the map's list that sends tonight (-1: every rift, a boss night), Other the night, Pos that rift (the core for -1); at dusk on a oneRiftPerNight map
        WaveStarted = 106,         // Id rift, Kind the boss's enemy kind when this rift sends the boss tonight (else -1), Other enemy count
        HearthfireLevel = 107,     // Other level
        HearthfireOut = 108,
        RiftClosed = 109,          // Id rift
        HeroDied = 110,
        HeroRespawned = 111,
        RunWon = 112,
        RunLost = 113,
        RuinLooted = 114,          // Id ruin
        WallRepaired = CoreEvents.WallRepaired, // Id wall, Other who mended it (a holy tower, the hero's unit id), Amount hit points (a tower: once a second)
        HeroGathered = 116,        // Id hero unit, Kind item, Other node id, Pos node: one item taken from a node (he keeps going)
        AttackWindup = CoreEvents.AttackWindup, // Id enemy, Kind its kind, Other wind-up length in ticks, Pos its target: play the wind-up, the hit lands when it ends
        NodeRegrown = CoreEvents.NodeRegrown, // Id node, Kind item, Pos node: a bare tree has wood again (it blocks the way again)
        NodeRemoved = CoreEvents.NodeRemoved, // Id node, Kind item, Pos node: the tree is gone, take its model away
        NodeSprouted = CoreEvents.NodeSprouted, NodePulled = World.EventNodePulled, // NodePulled (FTT-371): Id the node, Kind item, Other the gatherer, Pos its new spot under the gatherer. NodeSprouted: Id the new node, Kind item, Pos node: a grove grew a tree, it blocks its tile at once
        BuildStarted = CoreEvents.BuildStarted, // Id the thing, Kind its building or wall kind (-1 belt or fork), Other 1 a bridge tile (so on every site event), Amount seconds, Pos: a frame stands, read State.BuildProgress(Id)
        BuildDone = CoreEvents.BuildDone,       // Id, Kind, Pos: the frame became the real thing
        TakeDownStarted = CoreEvents.TakeDownStarted, // Id (a tree too: Kind its item), Kind, Amount seconds, Pos: it keeps working, read State.TakeDownProgress(Id)
        TakeDownDone = CoreEvents.TakeDownDone, // Id, Kind, Pos: gone, the refund is in the pile (a frame taken down mid rise: at once, no Started)
        TakeDownCancelled = CoreEvents.TakeDownCancelled, // Id, Kind, Pos: a second Take down, it stays
        HeroStackFull = 117,       // Id hero unit, Kind item, Other node or 0: that column is full, gathering or loading stops
        BuildingMoved = 118,
        BuildingUpgraded = 119,    // Id building, Kind building kind, Other new Material (1: stone), Pos       // Id building, Kind building kind, Other new rotation, Pos new place
    }

    public enum Phase : byte { Day = 0, Dusk = 1, Night = 2 }
    public enum Outcome : byte { Running = 0, Won = 1, Lost = 2 }
    public enum Weapon : byte { Bow = 0, Sword = 1 }
    public enum HeroState : byte { Idle = 0, Walking = 1, Gathering = 2, Loading = 3, Unloading = 4, Shooting = 5, Dead = 6 }
    /// <summary>
    /// 12 Nov (audit: no one stands still without a reason): why the hero stopped the gathering he was sent to. NothingLeft the node gave its
    /// last, CannotReach no spot he can walk to is close enough, StackFull that column is full, Taken a building now stands on it. Cleared by his next order.
    /// </summary>
    public enum HeroIdle : byte { None = 0, NothingLeft = 1, CannotReach = 2, StackFull = 3, Taken = 4 }
}
