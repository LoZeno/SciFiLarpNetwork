namespace SciFiLarpNetwork.Backend.Domain.ContentTrees;

/// <summary>Keeps the changes of a tree that can open or close a lock, which <see cref="ContentTreeAccess"/> reads.</summary>
public static class ContentLevelHistory
{
    /// <summary>
    /// The history of a tree saved before its changes were kept. Nobody had hacked anything in it then, so its present state
    /// is a complete start.
    /// </summary>
    /// <param name="treeId">The <see cref="ContentLevelChange.NodeId"/> of the tree itself.</param>
    /// <param name="level">The level of the tree itself.</param>
    /// <param name="nodes">The current folders and files.</param>
    public static ContentLevelChange[] StartOf(Guid treeId, int level, IEnumerable<ContentNode> nodes) =>
    [
        new ContentLevelChange(0, treeId, null, level),
        .. nodes.Select(node => new ContentLevelChange(0, node.Id, node.ParentId, node.Level))
    ];

    /// <param name="change"><see langword="null"/> for an event that touches no level and no place.</param>
    /// <returns>The history with the change, unless the node already has its level and place, as after a new name.</returns>
    public static ContentLevelChange[] With(ContentLevelChange[] changes, ContentLevelChange? change) =>
        change is null || IsKnown(changes, change) ? changes : [.. changes, change];

    private static bool IsKnown(ContentLevelChange[] changes, ContentLevelChange change) =>
        changes.LastOrDefault(known => known.NodeId == change.NodeId) is { } last
        && last with { Version = change.Version, Encryption = change.Encryption } == change;
}
