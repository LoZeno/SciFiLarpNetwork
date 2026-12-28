namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>A datapad with its tree of current folders and files, without the file bodies.</summary>
/// <param name="IsReadWrite">Whether players may delete files, copy files in and encrypt it (SPEC-66).</param>
/// <param name="Version">The version an edit of the datapad's own details must be based on.</param>
public sealed record DatapadDetails(
    Guid DatapadId,
    string Name,
    string? Description,
    string AccessCode,
    int HackingDifficulty,
    bool IsReadWrite,
    bool IsArchived,
    IReadOnlyList<DatapadFolderSummary> Folders,
    IReadOnlyList<DatapadFileSummary> Files,
    long Version);
