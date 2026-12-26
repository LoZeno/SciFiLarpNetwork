namespace SciFiLarpNetwork.Backend.Application.Encryption;

/// <summary>The signed-in character who approves a request; the caller has checked that it has Access Cybersecurity.</summary>
public sealed record EncryptionHelper(Guid CharacterId, Guid NetworkId);
