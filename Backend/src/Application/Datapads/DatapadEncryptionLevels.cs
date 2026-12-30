using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>The levels a character can give an item now, and the numbers their minigame goes by.</summary>
/// <param name="GameId">The game to go on with, for the client to keep its progress by; <see langword="null"/> before it starts.</param>
/// <param name="Choices">
/// The levels above the highest one on the item's path, up to the character's own, with the time of each; empty when none is
/// left.
/// </param>
/// <param name="MaxKeystrokesPerSecond">How many keys the minigame takes each second.</param>
/// <param name="Version">The version the encryption must be based on.</param>
public sealed record DatapadEncryptionLevels(
    Guid OpeningId,
    HackingTarget ItemKind,
    Guid ItemId,
    string Name,
    Guid? GameId,
    IReadOnlyList<EncryptionChoice> Choices,
    int MaxKeystrokesPerSecond,
    long Version);
