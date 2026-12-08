using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.Skills;

namespace SciFiLarpNetwork.Backend.Infrastructure.Skills;

/// <summary>Command steps for prerequisite groups, shared by the skill and talent services.</summary>
internal static class PrerequisiteWrites
{
    public static Guid[][] ToGroups(IReadOnlyList<IReadOnlyList<Guid>> groups) =>
        groups.Select(group => group.ToArray()).ToArray();

    public static bool SameGroups(Guid[][] current, Guid[][] requested) =>
        current.Length == requested.Length &&
        current.Zip(requested).All(pair => pair.First.SequenceEqual(pair.Second));

    public static CatalogOutcome CheckStructure(Guid entryId, Guid[][] groups) =>
        PrerequisiteGroups.FindStructuralProblem(entryId, groups) switch
        {
            PrerequisiteProblem.EmptyGroup => CatalogOutcome.EmptyPrerequisiteGroup,
            PrerequisiteProblem.SelfReference => CatalogOutcome.SelfPrerequisite,
            PrerequisiteProblem.DuplicateInGroup => CatalogOutcome.DuplicatePrerequisite,
            _ => CatalogOutcome.Succeeded
        };

    public static CatalogOutcome ToCatalogOutcome(PrerequisiteGraphOutcome outcome) =>
        outcome switch
        {
            PrerequisiteGraphOutcome.UnknownPrerequisite => CatalogOutcome.UnknownPrerequisite,
            PrerequisiteGraphOutcome.Loop => CatalogOutcome.PrerequisiteLoop,
            _ => CatalogOutcome.Succeeded
        };
}
