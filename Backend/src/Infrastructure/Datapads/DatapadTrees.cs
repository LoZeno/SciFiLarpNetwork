using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>Reads a datapad document as a content tree, and as the details the API shows.</summary>
internal static class DatapadTrees
{
    /// <summary>The current folders and files, as the tree rules see them.</summary>
    public static IReadOnlyList<ContentNode> CurrentNodes(DatapadDocument datapad) =>
    [
        .. datapad.Folders.Where(folder => !folder.IsRemoved).Select(ToNode),
        .. datapad.Files.Where(file => !file.IsRemoved).Select(ToNode)
    ];

    public static ContentNode ToNode(StoredDatapadFolder folder) =>
        new(folder.Id, ContentNodeKind.Folder, folder.ParentFolderId, folder.NormalizedName, folder.EncryptionLevel);

    public static ContentNode ToNode(StoredDatapadFile file) =>
        new(file.Id, ContentNodeKind.File, file.ParentFolderId, file.NormalizedTitle, file.EncryptionLevel);

    public static DatapadDetails ToDetails(DatapadDocument datapad)
    {
        var gates = ContentTree.Gates(CurrentNodes(datapad), datapad.HackingDifficulty);
        return new DatapadDetails(
            datapad.Id,
            datapad.Name,
            datapad.Description,
            datapad.AccessCode,
            datapad.HackingDifficulty,
            datapad.IsReadWrite,
            datapad.IsArchived,
            [.. datapad.Folders.Where(folder => !folder.IsRemoved).Select(folder => ToSummary(folder, gates))],
            [.. datapad.Files.Where(file => !file.IsRemoved).Select(file => ToSummary(file, gates))],
            datapad.DetailsVersion);
    }

    /// <summary>
    /// The highest level on the path from the datapad itself to <paramref name="node"/>, which its parent folder need not hold
    /// yet.
    /// </summary>
    public static int EffectiveLevel(DatapadDocument datapad, ContentNode node)
    {
        var gates = ContentTree.Gates(CurrentNodes(datapad), datapad.HackingDifficulty);
        var parent = datapad.Folders.FirstOrDefault(folder => folder.Id == node.ParentId && !folder.IsRemoved);
        var parentLevel = parent is null
            ? datapad.HackingDifficulty
            : Math.Max(parent.EncryptionLevel, GateOf(gates, parent.Id, parent.EncryptionLevel).InheritedLevel);
        return Math.Max(node.Level, parentLevel);
    }

    public static DatapadFileSummary ToSummary(DatapadDocument datapad, StoredDatapadFile file) =>
        ToSummary(file, ContentTree.Gates(CurrentNodes(datapad), datapad.HackingDifficulty));

    private static DatapadFolderSummary ToSummary(StoredDatapadFolder folder, IReadOnlyDictionary<Guid, ContentNodeGate> gates)
    {
        var gate = GateOf(gates, folder.Id, folder.EncryptionLevel);
        return new DatapadFolderSummary(folder.Id, folder.ParentFolderId, folder.Name, folder.EncryptionLevel,
            gate.InheritedLevel, gate.IsGate, folder.CreatedAtUtc, folder.Version);
    }

    private static DatapadFileSummary ToSummary(StoredDatapadFile file, IReadOnlyDictionary<Guid, ContentNodeGate> gates)
    {
        var gate = GateOf(gates, file.Id, file.EncryptionLevel);
        return new DatapadFileSummary(file.Id, file.ParentFolderId, file.Title, file.EncryptionLevel, gate.InheritedLevel,
            gate.IsGate, file.CreatedAtUtc, file.Version);
    }

    /// <summary>The tree rules keep every current node reachable from the top; this fallback is never expected.</summary>
    private static ContentNodeGate GateOf(IReadOnlyDictionary<Guid, ContentNodeGate> gates, Guid nodeId, int level) =>
        gates.TryGetValue(nodeId, out var gate) ? gate : new ContentNodeGate(nodeId, 0, level > 0);
}
