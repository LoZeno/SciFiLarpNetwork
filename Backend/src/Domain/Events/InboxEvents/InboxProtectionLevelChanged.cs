namespace SciFiLarpNetwork.Backend.Domain.Events.InboxEvents;

/// <summary>The inbox got a protection level, which replaces its old one (SPEC-69).</summary>
/// <param name="TargetName">The inbox address and its character when it happened, for the hacking log.</param>
/// <param name="HelperCharacterId">
/// Who approved the encryption, which may be the owner; <see langword="null"/> when a game master set the level.
/// </param>
/// <param name="EncryptionRequestId"><see langword="null"/> when a game master set the level.</param>
public sealed record InboxProtectionLevelChanged(
    Guid InboxId,
    Guid NetworkId,
    string TargetName,
    int PreviousLevel,
    int Level,
    Guid? HelperCharacterId,
    Guid? EncryptionRequestId,
    DateTimeOffset OccurredAtUtc);
