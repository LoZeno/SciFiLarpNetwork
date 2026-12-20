using SciFiLarpNetwork.Backend.Application.Skills;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Skills;

internal static class PrerequisiteRace
{
    /// <summary>
    /// Asserts that one of two edits that together close a loop was refused. The edits meet at the clock, before they load
    /// the prerequisite graph, so the refused one either loses the save or already finds the other edit in the graph.
    /// </summary>
    public static void AssertOnlyOneSucceeded(IEnumerable<CatalogOutcome> outcomes)
    {
        var refusal = Assert.Single(outcomes, outcome => outcome != CatalogOutcome.Succeeded);
        IEnumerable<CatalogOutcome> expected = [CatalogOutcome.ConcurrentChange, CatalogOutcome.PrerequisiteLoop];
        Assert.Contains(refusal, expected);
    }
}
