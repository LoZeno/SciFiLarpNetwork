namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <param name="IsLocked">Whether the folder needs its own hack; what it holds is then not listed.</param>
/// <param name="Level">The level of the lock, only while the game settings show levels to hackers (SPEC-26).</param>
public sealed record BreachFolderProperties(
    Guid FolderId,
    Guid? ParentFolderId,
    string Name,
    bool IsLocked,
    int? Level,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc);
