namespace SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;

/// <summary>
/// A helper, who may be the owner, opened the request for the first time, or again when their game had become longer, so it
/// lasts long enough for that game.
/// </summary>
/// <param name="Lifetime">
/// The time the helper got from then on. The request can last longer, since an opening never shortens it.
/// </param>
public sealed record EncryptionRequestOpened(
    Guid EncryptionRequestId,
    Guid HelperCharacterId,
    TimeSpan Lifetime,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset OccurredAtUtc);
