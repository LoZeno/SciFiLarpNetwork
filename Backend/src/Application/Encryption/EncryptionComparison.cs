namespace SciFiLarpNetwork.Backend.Application.Encryption;

/// <summary>The effective level of a folder or file, the highest on its path, before and after an encryption.</summary>
/// <param name="ItemVersion">The version of the folder or file that was compared.</param>
public sealed record EncryptionComparison(long ItemVersion, int LevelBefore, int LevelAfter);
