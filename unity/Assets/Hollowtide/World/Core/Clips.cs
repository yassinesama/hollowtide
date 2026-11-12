namespace Hollowtide.World
{
    // Every character animation the game plays, by name. Only these reach a build (the import in
    // World/Editor/SmallerImports.cs reads All), so code names a clip through this class: a clip not
    // listed here is a compile error, not a body that silently stands still. A new name goes here,
    // and SmallerImports.GetVersion goes up so the models import again.
    public static class Clips
    {
        public const string
            Idle = "Idle", IdleB = "Idle_B", Interact = "Interact", Cheer = "Cheer", SitFloor = "Sit_Floor_Idle",
            WalkA = "Walking_A", RunA = "Running_A", RunC = "Running_C", WalkSkeleton = "Walking_D_Skeletons",
            Chop1H = "1H_Melee_Attack_Chop", Chop2H = "2H_Melee_Attack_Chop",
            SliceAcross = "1H_Melee_Attack_Slice_Horizontal", SliceDown = "1H_Melee_Attack_Slice_Diagonal",
            Shoot2H = "2H_Ranged_Shoot", Spellcast = "Spellcast_Shoot", DeathA = "Death_A",
            Reload2H = "2H_Ranged_Reload", Aim2H = "2H_Ranged_Aiming", SpellRaise = "Spellcast_Raise", DeathSkeleton = "Death_C_Skeletons",
            HitA = "Hit_A", SpellSummon = "Spellcast_Summon",   // 11 Nov: crossbow reload and aim, the necromancer raise and summon, hit, a skeleton death
            WalkBack = "Walking_Backwards", StrafeLeft = "Running_Strafe_Left", StrafeRight = "Running_Strafe_Right";   // 12 Nov: feel's AimLegs (weapon faces the target)

        public static readonly string[] All =
        {
            Idle, IdleB, Interact, Cheer, SitFloor, WalkA, RunA, RunC, WalkSkeleton,
            Chop1H, Chop2H, SliceAcross, SliceDown, Shoot2H, Spellcast, DeathA,
            Reload2H, Aim2H, SpellRaise, DeathSkeleton, HitA, SpellSummon, WalkBack, StrafeLeft, StrafeRight,
        };

        // What the hero plays. Checked when he is made: a model without one of these logs an error.
        public static readonly string[] Hero = { Idle, Interact, Cheer, WalkA, RunA, Chop1H, Chop2H, SliceAcross, SliceDown, Shoot2H };
    }
}
