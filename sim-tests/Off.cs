using System;
using System.Collections.Generic;
using Xunit;
using Xunit.Abstractions;
using Xunit.Sdk;

namespace Hollowtide.Sim.Tests
{
    /// <summary>
    /// His call 28 Nov (FTT-434, make the tests much faster): the longest rules tests are turned off, their code kept. A test marked [OffFact]
    /// or [OffTheory] is skipped in every run (make sim-test, sim-fast, the live content run, the stamps, the push), whatever filter that run
    /// passes, and carries the trait Suite=Off. make sim-test-off runs them by hand (HT_TESTS_OFF=1 and --filter Suite=Off).
    /// This is the one place the switch lives: no run's filter needs to know about it.
    /// </summary>
    static class Off
    {
        public const string Trait = "Suite", Value = "Off";
        public const string Why = "turned off, his call 28 Nov (FTT-434): make sim-test-off runs it";
        public static bool Runs => Environment.GetEnvironmentVariable("HT_TESTS_OFF") == "1";
    }

    [TraitDiscoverer("Hollowtide.Sim.Tests.OffTraits", "Hollowtide.Sim.Tests")]
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class OffFactAttribute : FactAttribute, ITraitAttribute
    {
        public OffFactAttribute() { if (!Off.Runs) Skip = Off.Why; }
    }

    [TraitDiscoverer("Hollowtide.Sim.Tests.OffTraits", "Hollowtide.Sim.Tests")]
    [AttributeUsage(AttributeTargets.Method)]
    public sealed class OffTheoryAttribute : TheoryAttribute, ITraitAttribute
    {
        public OffTheoryAttribute() { if (!Off.Runs) Skip = Off.Why; }
    }

    /// <summary>Gives every [OffFact] and [OffTheory] test the trait Suite=Off.</summary>
    public sealed class OffTraits : ITraitDiscoverer
    {
        public IEnumerable<KeyValuePair<string, string>> GetTraits(IAttributeInfo traitAttribute)
        {
            yield return new KeyValuePair<string, string>(Off.Trait, Off.Value);
        }
    }
}
