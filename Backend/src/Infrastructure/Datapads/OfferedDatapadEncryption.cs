using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <param name="Game">The game that encrypting the item now would start.</param>
internal sealed record OfferedDatapadEncryption(Guid DatapadId, EncryptableDatapadItem Item, EncryptionGame Game);
