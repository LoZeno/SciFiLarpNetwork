using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Api.Computers;

/// <summary>The levels a character can give an item of a datapad, and the numbers their minigame goes by.</summary>
/// <param name="LowestLevel">One above the highest level on the item's path.</param>
/// <param name="HighestLevel">The character's own level; below <paramref name="LowestLevel"/> when no level is left.</param>
/// <param name="MaxKeystrokesPerSecond">How many keys the minigame takes each second.</param>
/// <param name="EncryptionSecondsPerLevel">How long the minigame takes at least for each level.</param>
public sealed record DatapadEncryptionLevelsProperties(
    HackingTarget ItemKind,
    Guid ItemId,
    string Name,
    int LowestLevel,
    int HighestLevel,
    int MaxKeystrokesPerSecond,
    int EncryptionSecondsPerLevel);
