namespace SciFiLarpNetwork.Backend.Domain.Events.StorageEvents;

/// <summary>The Storage itself got a protection level, which replaces its old one (SPEC-69).</summary>
/// <param name="StorageId">The Storage's own random identifier.</param>
/// <param name="TargetName">The Storage's label and its character when it happened, for the hacking log.</param>
/// <param name="HelperCharacterId">
/// Who approved the encryption, which may be the owner; <see langword="null"/> when a game master set the level.
/// </param>
/// <param name="EncryptionRequestId"><see langword="null"/> when a game master set the level.</param>
public sealed record StorageProtectionLevelChanged(
    Guid StorageStreamId,
    Guid StorageId,
    Guid NetworkId,
    string TargetName,
    int PreviousLevel,
    int Level,
    Guid? HelperCharacterId,
    Guid? EncryptionRequestId,
    DateTimeOffset OccurredAtUtc);
