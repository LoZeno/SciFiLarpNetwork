namespace SciFiLarpNetwork.Management.Api.Datapads;

/// <summary>A datapad with its tree of folders and files, listed without the files' texts.</summary>
/// <param name="IsReadWrite">Whether players may delete, encrypt and copy files to it.</param>
/// <param name="Version">The version of the datapad's own details; folder and file changes do not change it.</param>
internal sealed record DatapadProperties(
    Guid DatapadId,
    string Name,
    string? Description,
    string AccessCode,
    int HackingDifficulty,
    bool IsReadWrite,
    bool IsArchived,
    IReadOnlyList<DatapadFolderProperties> Folders,
    IReadOnlyList<DatapadFileProperties> Files,
    long Version);
