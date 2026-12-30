using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <summary>The levels a character can give an item of a datapad, and the numbers their minigame goes by.</summary>
/// <param name="Choices">
/// The levels above the highest one on the item's path, up to the character's own, with the shortest time of each; empty when
/// none is left.
/// </param>
/// <param name="MaxKeystrokesPerSecond">How many keys the minigame takes each second.</param>
public sealed record DatapadEncryptionLevelsProperties(
    HackingTarget ItemKind,
    Guid ItemId,
    string Name,
    IReadOnlyList<EncryptionChoice> Choices,
    int MaxKeystrokesPerSecond);
