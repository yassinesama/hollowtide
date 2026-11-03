using System.Collections.Generic;
using Hollowtide.Core;

namespace Hollowtide.Game
{
    // What the screen asks the sim to do. One record per action (CONTRACT.md section 4).

    public abstract record Command;
    /// <summary>rotation is 0, 90, 180 or 270 degrees.</summary>
    public record PlaceBuilding(string Kind, Vec2 Pos, int Rotation) : Command;
    /// <summary>A polyline of straight, axis aligned segments. The sim splits it into pieces.</summary>
    public record PlaceBelt(List<Vec2> Points) : Command;
    public record PlaceSplitter(Vec2 Pos, int Rotation) : Command;
    /// <summary>kind: palisade, stone or gate.</summary>
    public record PlaceWall(Vec2 From, Vec2 To, string Kind) : Command;
    /// <summary>Dismantle: refunds the full cost and anything inside to the pile.</summary>
    public record Remove(int Id) : Command;
    public record SetTargetRule(int Id, TargetRule Rule) : Command;
    public record SetRally(int BarracksId, Vec2 Pos) : Command;
    public record HeroMove(Vec2 Pos) : Command;
    public record HeroGather(int NodeId) : Command;
    public record HeroLoad(int StorehouseId, string Item) : Command;
    /// <summary>Into a tower, the Hearthfire, a barracks, a refiner or a storehouse.</summary>
    public record HeroUnload(int TargetId) : Command;
    public record HeroToggleWeapon() : Command;
    public record HeroCallUnits(float Radius) : Command;
    public record HeroReleaseUnits() : Command;
    /// <summary>0 pause, 1, 2, 3. Stored for the screen; Tick() always advances one tick.</summary>
    public record SetSpeed(int Speed) : Command;

    /// <summary>How a tower or unit picks its target. Same numbers as the Core rule.</summary>
    public enum TargetRule : byte { ClosestToHearthfire = 0, Strongest = 1, Weakest = 2 }

    /// <summary>The answer to Apply or Check. Reason is a short stable string the UI can show.</summary>
    public sealed class Result
    {
        public bool Ok { get; }
        public string Reason { get; }
        /// <summary>What a successful Remove gave back to the pile, item name to count. Null otherwise.</summary>
        public IReadOnlyDictionary<string, int> Refund { get; }
        /// <summary>The id of the thing just made (first belt piece for a belt), or 0.</summary>
        public int Id { get; }

        public Result(bool ok, string reason, IReadOnlyDictionary<string, int> refund = null, int id = 0)
        {
            Ok = ok; Reason = reason; Refund = refund; Id = id;
        }

        public static readonly Result Success = new Result(true, null);
        public static readonly Result Unchecked = new Result(true, "unchecked");
        public static Result Fail(string reason) => new Result(false, reason);
        public static Result Made(int id) => new Result(true, null, null, id);
        public override string ToString() => Ok ? (Reason == null ? "ok" : "ok " + Reason) : Reason;
    }

    public static class Reasons
    {
        public const string Blocked = "blocked";
        public const string OutOfFog = "out_of_fog";
        public const string NotANode = "not_a_node";
        public const string NightNoBuild = "night_no_build";
        public const string StackFull = "stack_full";
        public const string WrongItem = "wrong_item";
        public const string BadShape = "bad_shape";
        public const string UnknownKind = "unknown_kind";
        public const string NotRemovable = "not_removable";
        public const string HeroDead = "hero_dead";
        public const string StackEmpty = "stack_empty";
        public const string NotAStorehouse = "not_a_storehouse";
        public const string NoTarget = "no_target";
        public const string RunOver = "run_over";
        public const string Unchecked = "unchecked";
    }

    /// <summary>Every event type, Core and Game, in one list. SimEvent.Type holds these numbers.</summary>
    public enum EventType
    {
        BuildingPlaced = CoreEvents.BuildingPlaced,
        BuildingDestroyed = CoreEvents.BuildingDestroyed,
        ShotFired = CoreEvents.ShotFired,
        Hit = CoreEvents.Hit,
        Died = CoreEvents.Died,
        ItemArrived = CoreEvents.ItemArrived,
        ItemProduced = CoreEvents.ItemProduced,
        UnitMade = CoreEvents.UnitMade,
        WallDestroyed = CoreEvents.WallDestroyed,
        BeltIgnited = CoreEvents.BeltIgnited,  // Id belt piece

        HeroLoaded = 101,          // Kind item
        HeroUnloaded = 102,        // Kind item, Other target id
        PhaseChanged = 103,        // Kind phase (Phase enum)
        SeasonChanged = 104,       // Kind season index
        WavePreview = 105,         // Id rift
        WaveStarted = 106,         // Id rift, Other enemy count
        HearthfireLevel = 107,     // Other level
        HearthfireOut = 108,
        RiftClosed = 109,          // Id rift
        HeroDied = 110,
        HeroRespawned = 111,
        RunWon = 112,
        RunLost = 113,
        RuinLooted = 114,          // Id ruin
    }

    public enum Phase : byte { Day = 0, Dusk = 1, Night = 2 }
    public enum Outcome : byte { Running = 0, Won = 1, Lost = 2 }
    public enum Weapon : byte { Bow = 0, Sword = 1 }
    public enum HeroState : byte { Idle = 0, Walking = 1, Gathering = 2, Loading = 3, Unloading = 4, Shooting = 5, Dead = 6 }
}
