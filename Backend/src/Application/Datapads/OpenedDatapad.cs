namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>What a player sees of an opened datapad: nothing from behind a lock.</summary>
/// <param name="IsProtected">Whether the player has to hack the datapad; its folders and files are then left out.</param>
/// <param name="IsReadWrite">Whether the player may delete what is open to them (SPEC-66).</param>
/// <param name="Level">The level of the lock, only for a hacker who may see it.</param>
public sealed record OpenedDatapad(
    Guid OpeningId,
    Guid DatapadId,
    string Name,
    bool IsProtected,
    bool IsReadWrite,
    int? Level,
    IReadOnlyList<OpenedDatapadFolder> Folders,
    IReadOnlyList<OpenedDatapadFile> Files);
