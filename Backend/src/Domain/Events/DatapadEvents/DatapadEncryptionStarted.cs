using SciFiLarpNetwork.Backend.Domain.Encryption;

namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>
/// A character started the encryption game of an item, or started it anew in the same stream because the contents had changed by then (SPEC-73).
/// </summary>
/// <param name="GameStreamId">
/// The stream of the character's games for the item as it was. The <c>gameId</c> that clients get is another one, made from
/// this and the version of the event, so that each game has its own.
/// </param>
/// <param name="ItemId">The datapad itself, or a folder or file in it.</param>
public sealed record DatapadEncryptionStarted(
    Guid GameStreamId,
    Guid DatapadId,
    Guid ItemId,
    Guid CharacterId,
    EncryptionGame Game,
    DateTimeOffset OccurredAtUtc);
