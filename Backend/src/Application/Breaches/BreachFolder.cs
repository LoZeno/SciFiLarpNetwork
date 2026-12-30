namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <param name="IsLocked">Whether the folder needs its own hack; what it holds is then left out.</param>
/// <param name="Level">Its own level. The hacker sees the number only on a lock, while the game settings show levels.</param>
public sealed record BreachFolder(
    Guid FolderId,
    Guid? ParentFolderId,
    string Name,
    bool IsLocked,
    int Level,
    DateTimeOffset CreatedAtUtc,
    DateTimeOffset ChangedAtUtc);
