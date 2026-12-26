namespace SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;

/// <summary>A helper, who may be the owner, approved the request. Nothing is encrypted until the owner confirms.</summary>
/// <param name="Level">The helper's encryption level when they approved.</param>
public sealed record EncryptionRequestApproved(
    Guid EncryptionRequestId,
    Guid HelperCharacterId,
    Guid OwnerCharacterId,
    int Level,
    DateTimeOffset ExpiresAtUtc,
    DateTimeOffset OccurredAtUtc);
