using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.ContentTrees;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>Reduces a datapad document to what a player who opened it may see, by the gate rule of SPEC-37.</summary>
internal static class OpenedDatapads
{
    public static OpenedDatapad Read(DatapadDocument datapad, Guid openingId)
    {
        if (IsProtected(datapad))
        {
            return new OpenedDatapad(openingId, datapad.Name, IsProtected: true, [], []);
        }

        var gates = ReachedGates(datapad);
        return new OpenedDatapad(
            openingId,
            datapad.Name,
            IsProtected: false,
            [
                .. datapad.Folders.Where(folder => gates.ContainsKey(folder.Id)).Select(folder => new OpenedDatapadFolder(
                    folder.Id, folder.ParentFolderId, folder.Name, gates[folder.Id].IsGate, folder.CreatedAtUtc))
            ],
            [
                .. datapad.Files.Where(file => gates.ContainsKey(file.Id)).Select(file => new OpenedDatapadFile(
                    file.Id, file.ParentFolderId, file.Title, gates[file.Id].IsGate, file.CreatedAtUtc))
            ]);
    }

    /// <summary>The file when the player may read it; <see langword="null"/> when it is locked, removed or unknown.</summary>
    public static StoredDatapadFile? FindReadableFile(DatapadDocument datapad, Guid fileId) =>
        !IsProtected(datapad) && ReachedGates(datapad).TryGetValue(fileId, out var gate) && !gate.IsGate
            ? datapad.Files.FirstOrDefault(file => file.Id == fileId)
            : null;

    private static bool IsProtected(DatapadDocument datapad) => datapad.HackingDifficulty > 0;

    /// <summary>The current folders and files that no lock hides; a locked one is reached, what it holds is not.</summary>
    private static Dictionary<Guid, ContentNodeGate> ReachedGates(DatapadDocument datapad) =>
        ContentTree.Gates(DatapadTrees.CurrentNodes(datapad), datapad.HackingDifficulty)
            .Where(gate => gate.Value.InheritedLevel == 0)
            .ToDictionary();
}
