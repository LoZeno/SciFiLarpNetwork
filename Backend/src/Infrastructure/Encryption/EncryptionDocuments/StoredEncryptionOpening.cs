using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Infrastructure.Encryption.EncryptionDocuments;

/// <summary>What a helper got when they opened a request.</summary>
/// <param name="OpenedAtUtc">When they first opened it; their game cannot end before its time has passed since then.</param>
/// <param name="Lifetime">The longest time they got for their game.</param>
public sealed record StoredEncryptionOpening(EncryptionGame Game, DateTimeOffset OpenedAtUtc, TimeSpan Lifetime);
