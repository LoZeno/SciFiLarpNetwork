namespace SciFiLarpNetwork.Management.ViewModels.ContentTrees;

/// <summary>
/// Places a flat list of folders and files in a tree and remembers which folders are open, so the tree keeps its shape
/// when it is built again after a change or a reload. Inside each folder, folders come before files, each group ordered
/// by the chosen sort. The tree is built with a loop, never call-stack recursion, so a very deep tree cannot exhaust
/// the stack.
/// </summary>
public sealed class ContentTreeState
{
    private readonly HashSet<Guid> _expanded = [];

    /// <summary>The folders open now; a folder that no longer exists is forgotten at the next build.</summary>
    public IReadOnlyCollection<Guid> ExpandedFolderIds => _expanded;

    /// <summary>Forgets the open folders, for example when another datapad is shown.</summary>
    public void Reset() => _expanded.Clear();

    /// <summary>Opens <paramref name="folderId"/> and every folder above it, so the item inside can be seen.</summary>
    public void Reveal(IEnumerable<ContentTreeEntry> entries, Guid? folderId)
    {
        var parents = entries.Where(entry => entry.IsFolder).ToDictionary(entry => entry.Id, entry => entry.ParentId);
        var steps = 0;
        while (folderId is { } id && parents.TryGetValue(id, out var parentId) && steps++ <= parents.Count)
        {
            _expanded.Add(id);
            folderId = parentId;
        }
    }

    /// <returns>The top-level nodes, each holding its children.</returns>
    public IReadOnlyList<ContentTreeNode> Build(IReadOnlyCollection<ContentTreeEntry> entries, ContentTreeSort sort)
    {
        var folderIds = entries.Where(entry => entry.IsFolder).Select(entry => entry.Id).ToHashSet();
        _expanded.IntersectWith(folderIds);
        var children = entries.ToLookup(entry => entry.ParentId is { } parentId && folderIds.Contains(parentId) ? parentId : (Guid?)null);
        var roots = Ordered(children[null], sort).Select(NewNode).ToList();
        var pending = new Stack<ContentTreeNode>(roots);
        var visited = new HashSet<Guid>();
        while (pending.TryPop(out var node))
        {
            if (!node.IsFolder || !visited.Add(node.Id))
            {
                continue;
            }

            foreach (var child in Ordered(children[node.Id], sort).Select(NewNode))
            {
                node.Children.Add(child);
                pending.Push(child);
            }
        }

        return roots;
    }

    private ContentTreeNode NewNode(ContentTreeEntry entry) =>
        new(entry, _expanded.Contains(entry.Id), SetExpanded);

    private void SetExpanded(Guid folderId, bool isExpanded)
    {
        if (isExpanded)
        {
            _expanded.Add(folderId);
        }
        else
        {
            _expanded.Remove(folderId);
        }
    }

    private static IEnumerable<ContentTreeEntry> Ordered(IEnumerable<ContentTreeEntry> entries, ContentTreeSort sort)
    {
        var foldersFirst = entries.OrderByDescending(entry => entry.IsFolder);
        return sort == ContentTreeSort.CreatedAt
            ? foldersFirst.ThenBy(entry => entry.CreatedAtUtc).ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase)
            : foldersFirst.ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase).ThenBy(entry => entry.CreatedAtUtc);
    }
}
