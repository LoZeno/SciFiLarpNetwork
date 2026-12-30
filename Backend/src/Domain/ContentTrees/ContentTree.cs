using System.Text;

namespace SciFiLarpNetwork.Backend.Domain.ContentTrees;

/// <summary>
/// The rules of a tree of folders and files, shared by datapads and personal files: names and their uniqueness within a
/// folder, moves, the size limit, and gates. Every walk of the tree is a loop over the nodes, never call-stack
/// recursion, so a very deep tree cannot exhaust the stack.
/// </summary>
public static class ContentTree
{
    public const int MaximumNameLength = 128;

    /// <summary>The most current folders and files one tree holds together.</summary>
    public const int MaximumNodes = 200;

    /// <summary>A folder name or file title is 1–128 characters after trimming, without control characters.</summary>
    public static bool IsValidName(string? name) =>
        !string.IsNullOrWhiteSpace(name) && name.Trim() is var trimmed &&
        trimmed.Length <= MaximumNameLength && !trimmed.Any(char.IsControl);

    /// <summary>A protection level is a whole number of 0 or more; there is no maximum.</summary>
    public static bool IsValidLevel(int level) => level >= 0;

    /// <summary>The form used for uniqueness: trimmed, Unicode compatibility-normalized, and upper-cased.</summary>
    public static string Normalize(string name) => name.Trim().Normalize(NormalizationForm.FormKC).ToUpperInvariant();

    /// <summary>
    /// Checks placing <paramref name="placed"/>, a new node or a changed version of a current one, in the tree of the
    /// <paramref name="current"/> nodes.
    /// </summary>
    public static ContentTreeProblem CheckPlacement(IReadOnlyCollection<ContentNode> current, ContentNode placed)
    {
        if (placed.Kind == ContentNodeKind.Folder && placed.ParentId == placed.Id)
        {
            return ContentTreeProblem.MoveIntoItself;
        }

        var others = current.Where(node => node.Id != placed.Id).ToDictionary(node => node.Id);
        if (placed.ParentId is { } parentId &&
            (!others.TryGetValue(parentId, out var parent) || parent.Kind != ContentNodeKind.Folder))
        {
            return ContentTreeProblem.UnknownFolder;
        }

        if (placed.Kind == ContentNodeKind.Folder && IsInside(others, placed.ParentId, placed.Id))
        {
            return ContentTreeProblem.MoveIntoItself;
        }

        if (others.Values.Any(node => node.ParentId == placed.ParentId && node.NormalizedName == placed.NormalizedName))
        {
            return ContentTreeProblem.NameAlreadyUsed;
        }

        return others.Count >= MaximumNodes && others.Count == current.Count
            ? ContentTreeProblem.TooManyNodes
            : ContentTreeProblem.None;
    }

    /// <summary>Checks removing the current folder or file <paramref name="nodeId"/>: a folder must be empty.</summary>
    public static ContentTreeProblem CheckRemoval(IReadOnlyCollection<ContentNode> current, Guid nodeId) =>
        current.Any(node => node.ParentId == nodeId) ? ContentTreeProblem.FolderNotEmpty : ContentTreeProblem.None;

    /// <summary>
    /// Works out the gates of every node reachable from the top of the tree; each node has one parent, so each is
    /// visited once. The top opens at
    /// <paramref name="rootLevel"/>; a node whose own level is higher than its parent's opening level is a gate and opens
    /// at its own level, and any other node opens with its parent.
    /// </summary>
    public static IReadOnlyDictionary<Guid, ContentNodeGate> Gates(IReadOnlyCollection<ContentNode> current, int rootLevel)
    {
        var children = current.ToLookup(node => node.ParentId);
        var gates = new Dictionary<Guid, ContentNodeGate>();
        var pending = new Queue<(Guid? FolderId, int OpeningLevel)>();
        pending.Enqueue((null, rootLevel));
        while (pending.TryDequeue(out var folder))
        {
            foreach (var child in children[folder.FolderId])
            {
                var isGate = child.Level > folder.OpeningLevel;
                gates[child.Id] = new ContentNodeGate(child.Id, folder.OpeningLevel, isGate);
                if (child.Kind == ContentNodeKind.Folder)
                {
                    pending.Enqueue((child.Id, isGate ? child.Level : folder.OpeningLevel));
                }
            }
        }

        return gates;
    }

    /// <returns>Every file inside the folder, down to the last subfolder; <see langword="null"/> stands for the whole tree.</returns>
    public static IReadOnlyList<Guid> FilesWithin(IReadOnlyCollection<ContentNode> current, Guid? folderId)
    {
        var children = current.ToLookup(node => node.ParentId);
        var files = new List<Guid>();
        var pending = new Queue<Guid?>([folderId]);
        while (pending.TryDequeue(out var parentId))
        {
            foreach (var child in children[parentId])
            {
                if (child.Kind == ContentNodeKind.Folder)
                {
                    pending.Enqueue(child.Id);
                }
                else
                {
                    files.Add(child.Id);
                }
            }
        }

        return files;
    }

    /// <summary>Whether <paramref name="folderId"/> is <paramref name="ancestorId"/> or sits inside it.</summary>
    private static bool IsInside(Dictionary<Guid, ContentNode> nodes, Guid? folderId, Guid ancestorId)
    {
        var steps = 0;
        while (folderId is { } id && steps++ <= nodes.Count)
        {
            if (id == ancestorId)
            {
                return true;
            }

            folderId = nodes.TryGetValue(id, out var node) ? node.ParentId : null;
        }

        return false;
    }
}
