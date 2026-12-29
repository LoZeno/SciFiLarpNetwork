namespace SciFiLarpNetwork.Backend.Domain.ContentTrees;

/// <summary>The changes of a tree played again for one character, who may have hacked or encrypted some of its nodes.</summary>
internal sealed class ContentTreeReplay(Guid treeId, Guid characterId)
{
    private readonly Dictionary<Guid, ContentLevelChange> nodes = [];

    /// <summary>What a hack or the character's own encryption opened. It waits while something above it is locked.</summary>
    private readonly HashSet<Guid> opened = [];

    /// <summary>
    /// The nodes the character got past without the help of a level they gave themselves: by a hack, or by the gate rule.
    /// </summary>
    private readonly HashSet<Guid> passed = [];

    /// <summary>The part of <see cref="opened"/> that the character's own encryptions keep open.</summary>
    private readonly HashSet<Guid> lasting = [];

    /// <summary>The folder each removed node of <see cref="lasting"/> was in, where a restore gives the access back.</summary>
    private readonly Dictionary<Guid, Guid?> removedLasting = [];

    /// <summary>The level of a node the character encrypted, as it was before.</summary>
    private readonly Dictionary<Guid, int> levelsBeforeEncryption = [];

    /// <summary>
    /// What was locked for the character inside something they encrypted. Its lock ignores the level they gave, so that
    /// encrypting never takes the place of a hack.
    /// </summary>
    private readonly HashSet<(Guid NodeId, Guid EncryptedId)> stillLocked = [];

    public void ApplyHack(Guid nodeId)
    {
        if (nodes.ContainsKey(nodeId))
        {
            opened.Add(nodeId);
            passed.Add(nodeId);
            KeepWhatIsOpen();
        }
    }

    public void Apply(ContentLevelChange change)
    {
        if (change.Encryption is { } encryption && encryption.CharacterId == characterId)
        {
            ApplyOwnEncryption(change, encryption);
        }
        else if (change.IsRemoved)
        {
            Remove(change.NodeId);
        }
        else if (nodes.TryGetValue(change.NodeId, out var before))
        {
            Replace(before, change);
        }
        else
        {
            Add(change);
        }

        KeepWhatIsOpen();
    }

    /// <returns>The tree itself and every node whose parent is open to the character.</returns>
    public Dictionary<Guid, ContentNodeAccess> Reach() =>
        ReachNodes().ToDictionary(node => node.Key, node => node.Value.Access);

    private Dictionary<Guid, (ContentNodeAccess Access, bool IsPassed)> ReachNodes()
    {
        var reached = new Dictionary<Guid, (ContentNodeAccess Access, bool IsPassed)>();
        if (!nodes.TryGetValue(treeId, out var tree))
        {
            return reached;
        }

        var lockedIds = stillLocked.Select(locked => locked.NodeId).ToHashSet();
        var children = nodes.Values.Where(node => node.NodeId != treeId).ToLookup(node => node.ParentId);
        var pending = new Queue<(Guid? FolderId, int EffectiveLevel, int PassedLevel)>();
        var isTreeOpen = tree.Level == 0 || opened.Contains(treeId);
        reached[treeId] = (new ContentNodeAccess(isTreeOpen, tree.Level, tree.Level), isTreeOpen && IsPassed(tree, 0));
        if (isTreeOpen)
        {
            pending.Enqueue((null, tree.Level, reached[treeId].IsPassed ? LevelWithoutEncryption(tree) : 0));
        }

        while (pending.TryDequeue(out var folder))
        {
            foreach (var child in children[folder.FolderId])
            {
                var inherited = lockedIds.Contains(child.NodeId) ? folder.PassedLevel : folder.EffectiveLevel;
                var access = new ContentNodeAccess(child.Level <= inherited || opened.Contains(child.NodeId), child.Level,
                    Math.Max(child.Level, folder.EffectiveLevel));
                var isPassed = access.IsOpen && IsPassed(child, folder.PassedLevel);
                reached[child.NodeId] = (access, isPassed);
                if (access.IsOpen)
                {
                    pending.Enqueue((child.NodeId, access.EffectiveLevel,
                        isPassed ? Math.Max(LevelWithoutEncryption(child), folder.PassedLevel) : folder.PassedLevel));
                }
            }
        }

        return reached;
    }

    private bool IsPassed(ContentLevelChange node, int passedLevel) =>
        passed.Contains(node.NodeId) || LevelWithoutEncryption(node) <= passedLevel;

    private void ApplyOwnEncryption(ContentLevelChange change, ContentEncryption encryption)
    {
        // A hack that has ended is not played again, so what was open then but is not now was hacked.
        var openWithoutEndedHacks = OpenNodes();
        passed.UnionWith(encryption.OpenNodeIds.Where(nodeId => !openWithoutEndedHacks.Contains(nodeId)));
        levelsBeforeEncryption[change.NodeId] = LevelWithoutEncryption(nodes[change.NodeId]);
        nodes[change.NodeId] = change;
        opened.UnionWith(encryption.OpenNodeIds);
        lasting.UnionWith(encryption.OpenNodeIds);
        stillLocked.RemoveWhere(locked => encryption.OpenNodeIds.Contains(locked.NodeId));
        stillLocked.UnionWith(nodes.Keys
            .Where(nodeId => nodeId != change.NodeId && IsWithin(nodeId, change.NodeId)
                && !encryption.OpenNodeIds.Contains(nodeId))
            .Select(nodeId => (nodeId, change.NodeId)));
    }

    private void Remove(Guid nodeId)
    {
        if (lasting.Contains(nodeId))
        {
            removedLasting[nodeId] = nodes[nodeId].ParentId;
        }

        Close(nodeId);
        stillLocked.RemoveWhere(locked => locked.NodeId == nodeId);
        nodes.Remove(nodeId);
    }

    private void Add(ContentLevelChange change)
    {
        nodes[change.NodeId] = change;
        if (removedLasting.Remove(change.NodeId, out var folderId) && folderId == change.ParentId)
        {
            opened.Add(change.NodeId);
            lasting.Add(change.NodeId);
        }
    }

    /// <summary>Closes a raised or moved node; what it holds stays opened and waits behind it.</summary>
    private void Replace(ContentLevelChange before, ContentLevelChange change)
    {
        nodes[change.NodeId] = change;
        var isMoved = change.ParentId != before.ParentId;
        if (isMoved || change.Level > before.Level)
        {
            Close(change.NodeId);
        }
        else if (levelsBeforeEncryption.TryGetValue(change.NodeId, out var level))
        {
            levelsBeforeEncryption[change.NodeId] = Math.Min(level, change.Level);
        }

        if (isMoved)
        {
            stillLocked.RemoveWhere(locked => !IsWithin(locked.NodeId, locked.EncryptedId));
        }
    }

    private void Close(Guid nodeId)
    {
        opened.Remove(nodeId);
        passed.Remove(nodeId);
        lasting.Remove(nodeId);
        levelsBeforeEncryption.Remove(nodeId);
    }

    /// <summary>
    /// Records what is open now, so that a level lowered later above it does not close it. While nothing was opened only
    /// unprotected nodes are open, and those need no record.
    /// </summary>
    private void KeepWhatIsOpen()
    {
        if (opened.Count > 0)
        {
            var reached = ReachNodes();
            opened.UnionWith(reached.Where(node => node.Value.Access.IsOpen).Select(node => node.Key));
            passed.UnionWith(reached.Where(node => node.Value.IsPassed).Select(node => node.Key));
        }
    }

    private HashSet<Guid> OpenNodes() =>
        [.. ReachNodes().Where(node => node.Value.Access.IsOpen).Select(node => node.Key)];

    private int LevelWithoutEncryption(ContentLevelChange node) =>
        levelsBeforeEncryption.GetValueOrDefault(node.NodeId, node.Level);

    private bool IsWithin(Guid nodeId, Guid ancestorId)
    {
        if (ancestorId == treeId)
        {
            return nodes.ContainsKey(nodeId);
        }

        for (Guid? current = nodeId; current is { } id; current = nodes.GetValueOrDefault(id)?.ParentId)
        {
            if (id == ancestorId)
            {
                return true;
            }
        }

        return false;
    }
}
