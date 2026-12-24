namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>What a player sees of an opened datapad: no levels, and nothing from behind a lock.</summary>
/// <param name="IsProtected">Whether the datapad needs hacking; its folders and files are then left out.</param>
public sealed record OpenedDatapad(
    Guid OpeningId,
    string Name,
    bool IsProtected,
    IReadOnlyList<OpenedDatapadFolder> Folders,
    IReadOnlyList<OpenedDatapadFile> Files);
