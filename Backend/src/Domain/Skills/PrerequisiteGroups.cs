namespace SciFiLarpNetwork.Backend.Domain.Skills;

/// <summary>
/// Rules for prerequisites written as requirement groups, shared by skills and talents. A character must meet every
/// group, and meets a group by having at least one of its entries.
/// </summary>
public static class PrerequisiteGroups
{
    public static PrerequisiteProblem FindStructuralProblem(
        Guid ownerId,
        IReadOnlyList<IReadOnlyList<Guid>> groups)
    {
        foreach (var group in groups)
        {
            if (group.Count == 0)
            {
                return PrerequisiteProblem.EmptyGroup;
            }

            if (group.Contains(ownerId))
            {
                return PrerequisiteProblem.SelfReference;
            }

            if (group.Distinct().Count() != group.Count)
            {
                return PrerequisiteProblem.DuplicateInGroup;
            }
        }

        return PrerequisiteProblem.None;
    }

    public static IReadOnlySet<Guid> Referenced(IReadOnlyList<IReadOnlyList<Guid>> groups) =>
        groups.SelectMany(group => group).ToHashSet();

    public static bool AreMet(IReadOnlyList<IReadOnlyList<Guid>> groups, IReadOnlySet<Guid> owned) =>
        Unmet(groups, owned).Count == 0;

    /// <summary>The groups with no entry in <paramref name="owned"/>.</summary>
    public static IReadOnlyList<IReadOnlyList<Guid>> Unmet(
        IReadOnlyList<IReadOnlyList<Guid>> groups,
        IReadOnlySet<Guid> owned) =>
        [.. groups.Where(group => !group.Any(owned.Contains))];

    /// <summary>
    /// Whether removing <paramref name="removed"/> breaks the groups: one of them lists a removed entry and has no
    /// entry left in <paramref name="owned"/>.
    /// </summary>
    public static bool NeedAnyOf(
        IReadOnlyList<IReadOnlyList<Guid>> groups,
        IReadOnlySet<Guid> removed,
        IReadOnlySet<Guid> owned) =>
        BrokenByRemoving(groups, removed, owned).Count > 0;

    /// <summary>
    /// The groups that list an entry of <paramref name="removed"/> and have no entry left in
    /// <paramref name="owned"/>; groups that were unmet before the removal are left out.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<Guid>> BrokenByRemoving(
        IReadOnlyList<IReadOnlyList<Guid>> groups,
        IReadOnlySet<Guid> removed,
        IReadOnlySet<Guid> owned) =>
        [.. Unmet(groups, owned).Where(group => group.Any(removed.Contains))];

    /// <summary>
    /// Reports whether giving <paramref name="ownerId"/> the <paramref name="groups"/> would make it require
    /// itself through any chain of prerequisites. Every entry in every group is followed, including choices.
    /// </summary>
    /// <param name="prerequisitesOf">The current prerequisite groups of other entries; unknown entries have none.</param>
    public static bool CreatesLoop(
        Guid ownerId,
        IReadOnlyList<IReadOnlyList<Guid>> groups,
        Func<Guid, IReadOnlyList<IReadOnlyList<Guid>>> prerequisitesOf)
    {
        var visited = new HashSet<Guid>();
        var pending = new Queue<Guid>(Referenced(groups));
        while (pending.TryDequeue(out var current))
        {
            if (current == ownerId)
            {
                return true;
            }

            if (!visited.Add(current))
            {
                continue;
            }

            foreach (var next in Referenced(prerequisitesOf(current)))
            {
                pending.Enqueue(next);
            }
        }

        return false;
    }
}
