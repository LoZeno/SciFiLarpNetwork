namespace SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;

/// <summary>A helper opened the request for the first time, so its time started again.</summary>
public sealed record EncryptionRequestOpened(
    Guid EncryptionRequestId,
    Guid HelperCharacterId,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset OccurredAtUtc);
