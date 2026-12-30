namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <param name="IsLocked">Whether the file needs its own hack; it can then be neither read nor copied.</param>
/// <param name="Level">The level of the lock, only while the game settings show levels to hackers (SPEC-26).</param>
public sealed record BreachFileProperties(
    Guid FileId,
    Guid? ParentFolderId,
    string Title,
    bool IsLocked,
    int? Level,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc);
