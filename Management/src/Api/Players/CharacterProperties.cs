namespace SciFiLarpNetwork.Management.Api.Players;

internal sealed record CharacterProperties(
    Guid CharacterId,
    int Number,
    Guid PlayerId,
    string PlayerDisplayName,
    string Name,
    string? Title,
    CategoryReferenceProperties? Species,
    string? Gender,
    CategoryReferenceProperties? CharacterType,
    int ExperiencePoints,
    string Status,
    DateOnly? DeathDate,
    string Kind,
    bool HasDefaultNetwork,
    IReadOnlyList<Guid> NetworkIds,
    IReadOnlyList<InboxProperties> Inboxes,
    string QrIdentifier,
    string? SignInUserName,
    IReadOnlyList<CharacterStatValueProperties> Stats,
    bool IsArchived,
    long Version);
