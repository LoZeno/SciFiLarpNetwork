namespace SciFiLarpNetwork.Backend.Domain.Encryption;

/// <summary>A level to give, and how long its game takes at least.</summary>
public sealed record EncryptionChoice(int Level, long Seconds);
