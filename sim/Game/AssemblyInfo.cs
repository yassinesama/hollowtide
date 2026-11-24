#nullable enable
using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo("Hollowtide.Sim.Tests")]
[assembly: InternalsVisibleTo("Hollowtide.Headless")]

namespace System.Runtime.CompilerServices
{
    // Lets C# 9 records (the commands) compile on netstandard2.1.
    internal static class IsExternalInit { }
}
