namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <param name="IsLocked">Whether the file needs its own hack; it can then be neither read nor copied.</param>
/// <param name="Level">Its own level. The hacker sees the number only on a lock, while the game settings show levels.</param>
public sealed record BreachFile(
    Guid FileId,
    Guid? ParentFolderId,
    string Title,
    bool IsLocked,
    int Level,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc);
