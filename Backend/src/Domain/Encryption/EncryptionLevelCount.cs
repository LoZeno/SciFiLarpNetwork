namespace SciFiLarpNetwork.Backend.Domain.Encryption;

/// <summary>How many files or messages have an effective level.</summary>
public sealed record EncryptionLevelCount(int Level, int Count);
