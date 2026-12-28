namespace SciFiLarpNetwork.Backend.Domain.ContentTrees;

/// <summary>
/// What a character's won challenges open in a tree, by the gate rule of SPEC-37. The present levels alone do not tell:
/// raising or moving an opened node closes it, and lowering a level never closes anything. So the changes of the tree
/// are played again from the start, with each success in its place among them.
/// </summary>
public static class ContentTreeAccess
{
    /// <param name="treeId">The <see cref="ContentLevelChange.NodeId"/> of the tree itself.</param>
    /// <param name="changes">Every change of the tree, oldest first.</param>
    /// <param name="hacks">The successes that still last.</param>
    /// <returns>
    /// The tree itself and every current node whose parent is open to the character. A node inside a locked one is left out.
    /// </returns>
    public static IReadOnlyDictionary<Guid, ContentNodeAccess> Of(Guid treeId, IReadOnlyCollection<ContentLevelChange> changes,
        IReadOnlyCollection<ContentNodeHack> hacks)
    {
        var nodes = new Dictionary<Guid, ContentLevelChange>();
        var opened = new HashSet<Guid>();
        var waiting = new Queue<ContentNodeHack>(hacks.OrderBy(hack => hack.Version));
        foreach (var change in changes)
        {
            ApplyHacks(treeId, nodes, opened, waiting, before: change.Version);
            Apply(change, nodes, opened);
            KeepWhatIsOpen(treeId, nodes, opened);
        }

        ApplyHacks(treeId, nodes, opened, waiting, before: long.MaxValue);
        return Reach(treeId, nodes, opened);
    }

    private static void ApplyHacks(Guid treeId, Dictionary<Guid, ContentLevelChange> nodes, HashSet<Guid> opened,
        Queue<ContentNodeHack> waiting, long before)
    {
        while (waiting.TryPeek(out var hack) && hack.Version < before)
        {
            waiting.Dequeue();
            if (nodes.ContainsKey(hack.NodeId))
            {
                opened.Add(hack.NodeId);
                KeepWhatIsOpen(treeId, nodes, opened);
            }
        }
    }

    /// <summary>Closes a raised, moved or removed node; what it holds stays opened and waits behind it.</summary>
    private static void Apply(ContentLevelChange change, Dictionary<Guid, ContentLevelChange> nodes, HashSet<Guid> opened)
    {
        if (change.IsRemoved || (nodes.TryGetValue(change.NodeId, out var before)
                && (change.Level > before.Level || change.ParentId != before.ParentId)))
        {
            opened.Remove(change.NodeId);
        }

        if (change.IsRemoved)
        {
            nodes.Remove(change.NodeId);
        }
        else
        {
            nodes[change.NodeId] = change;
        }
    }

    /// <summary>
    /// Records what is open now, so that a level lowered later above it does not close it. Without any success only
    /// unprotected nodes are open, and those need no record.
    /// </summary>
    private static void KeepWhatIsOpen(Guid treeId, Dictionary<Guid, ContentLevelChange> nodes, HashSet<Guid> opened)
    {
        if (opened.Count > 0)
        {
            opened.UnionWith(Reach(treeId, nodes, opened).Where(node => node.Value.IsOpen).Select(node => node.Key));
        }
    }

    private static Dictionary<Guid, ContentNodeAccess> Reach(Guid treeId, Dictionary<Guid, ContentLevelChange> nodes,
        HashSet<Guid> opened)
    {
        var reached = new Dictionary<Guid, ContentNodeAccess>();
        if (!nodes.TryGetValue(treeId, out var tree))
        {
            return reached;
        }

        var children = nodes.Values.Where(node => node.NodeId != treeId).ToLookup(node => node.ParentId);
        var pending = new Queue<(Guid? FolderId, int EffectiveLevel)>();
        reached[treeId] = new ContentNodeAccess(tree.Level == 0 || opened.Contains(treeId), tree.Level, tree.Level);
        if (reached[treeId].IsOpen)
        {
            pending.Enqueue((null, tree.Level));
        }

        while (pending.TryDequeue(out var folder))
        {
            foreach (var child in children[folder.FolderId])
            {
                var access = new ContentNodeAccess(child.Level <= folder.EffectiveLevel || opened.Contains(child.NodeId),
                    child.Level, Math.Max(child.Level, folder.EffectiveLevel));
                reached[child.NodeId] = access;
                if (access.IsOpen)
                {
                    pending.Enqueue((child.NodeId, access.EffectiveLevel));
                }
            }
        }

        return reached;
    }
}
