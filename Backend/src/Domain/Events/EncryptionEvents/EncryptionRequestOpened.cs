using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;

/// <summary>
/// A helper, who may be the owner, opened the request for the first time, or again when a higher level of theirs had made their game longer, so it
/// lasts long enough for that game.
/// </summary>
/// <param name="Game">The terms of the helper's game, which stay those of their first opening.</param>
/// <param name="Lifetime">
/// The time the helper got from then on. The request can last longer, since an opening never shortens it.
/// </param>
public sealed record EncryptionRequestOpened(
    Guid EncryptionRequestId,
    Guid HelperCharacterId,
    EncryptionGame Game,
    TimeSpan Lifetime,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset OccurredAtUtc);
