namespace SciFiLarpNetwork.Backend.Infrastructure.ProtectionLevels;

/// <summary>The approved encryption request that gives a level, and who approved it.</summary>
internal sealed record LevelHelp(Guid HelperCharacterId, Guid EncryptionRequestId);
