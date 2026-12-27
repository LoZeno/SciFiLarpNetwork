namespace SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;

/// <summary>
/// A helper, who may be the owner, opened the request, with a higher level than anyone who opened it before, so it lasts
/// long enough for their game.
/// </summary>
/// <param name="HelperLevel">The helper's own level, the highest they can give.</param>
public sealed record EncryptionRequestOpened(
    Guid EncryptionRequestId,
    Guid HelperCharacterId,
    int HelperLevel,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset OccurredAtUtc);
