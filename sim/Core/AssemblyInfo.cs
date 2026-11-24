#nullable enable
using System.Runtime.CompilerServices;

// The game layer, the tests and the headless runner may write into the stores directly.
// The screen (Unity) only sees the public read-only side.
[assembly: InternalsVisibleTo("Hollowtide.Game")]
[assembly: InternalsVisibleTo("Hollowtide.Sim.Tests")]
[assembly: InternalsVisibleTo("Hollowtide.Headless")]

namespace System.Runtime.CompilerServices
{
    // Lets C# 9 records and init setters compile on netstandard2.1 (Unity and dotnet both).
    internal static class IsExternalInit { }
}
