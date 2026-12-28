using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;

/// <summary>
/// A character won the challenge against a datapad, or against a folder or file in one (SPEC-37). It is written to the
/// character's own stream for that datapad.
/// </summary>
/// <param name="ItemId">The datapad itself, or the folder or file.</param>
/// <param name="DatapadVersion">The version of the datapad whose level was beaten. A later one can close the item again.</param>
/// <param name="OpenUntilUtc">The end of the game day, when the success stops counting.</param>
public sealed record DatapadItemHacked(
    Guid CharacterId,
    Guid DatapadId,
    HackingTarget Target,
    Guid ItemId,
    string ItemName,
    int Level,
    long DatapadVersion,
    Guid ChallengeId,
    Guid? NetworkId,
    Guid? DeviceId,
    DateTimeOffset OpenUntilUtc,
    DateTimeOffset OccurredAtUtc);
