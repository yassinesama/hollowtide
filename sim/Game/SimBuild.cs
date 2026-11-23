#nullable enable
namespace Hollowtide.Game
{
    /// <summary>
    /// The build stamp (11 Nov night, DESIGN.md "audit": stamp every build and save with the rules version). The two commits the sim was built
    /// from. Here they say "dev"; shift-world's bridge sync writes the real ones into its copy (the lines below, as they are), so every save
    /// header and run log made by the game names the sim and the content it ran on, and a bug log is replayed on the same rules.
    /// </summary>
    public static class SimBuild
    {
        public const string Commit = "dev";
        public const string ContentCommit = "dev";
    }
}
