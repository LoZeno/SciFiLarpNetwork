using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>
/// A character started the encryption game of an item, or started it anew because the item held more by then (SPEC-73).
/// </summary>
/// <param name="ItemId">The datapad itself, or a folder or file in it.</param>
public sealed record DatapadEncryptionStarted(
    Guid GameId,
    Guid DatapadId,
    Guid ItemId,
    Guid CharacterId,
    EncryptionGame Game,
    DateTimeOffset OccurredAtUtc);
