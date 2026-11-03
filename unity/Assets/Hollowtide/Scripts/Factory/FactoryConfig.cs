namespace Hollowtide.Factory
{
    // Every number of the factory proof in one place. Belt speed and spacing are the two the brief
    // asked for; the rest are the timings of the drill, the forge, the tower and the hero's hands.
    public static class FactoryConfig
    {
        public const float BeltSpeed = 1.6f;      // metres per second, the same on every belt
        public const float ItemSpacing = 1.1f;    // metres between two items on a belt, never closer

        public const float DrillEvery = 0.9f;     // seconds between two iron ores from the drill
        public const float ForgeTime = 1.2f;      // seconds an ore spends in the forge before a bar comes out
        public const float SampleEvery = 0.7f;    // seconds between two items on the sample belt
        public const float TowerShotEvery = 1.4f; // seconds between two tower shots while the hopper has ammo
        public const int HopperMax = 10;          // shots a tower holds
        public const int StackMax = 10;           // items the hero carries
        public const float FlyTime = 0.28f;       // seconds an item takes to fly to or from the hero
        public const float FlyGap = 0.09f;        // seconds between two flying items
        public const int StartBars = 12;          // iron bars already in the storehouse at start
        public const int StartWood = 40;          // wood already in the storehouse at start (nothing refills it yet)
        public const float HeroSpeed = 4.2f;      // metres per second, empty handed
        public const float HeroLoadedSpeed = 3.0f;// metres per second with a stack on his back
        public const float HeroIdleDemo = 6f;     // seconds without input before the hero runs his demo loop
    }
}
