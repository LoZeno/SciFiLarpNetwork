using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Domain.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.HackingLog;

namespace SciFiLarpNetwork.Backend.Application.HackingLog;

/// <param name="Character">The character who acted or, in an entry nobody made, the character it is about.</param>
/// <param name="AdministratorName">The account name, when a game master acted.</param>
/// <param name="DeviceId">Set also when <paramref name="DeviceName"/> is no longer known.</param>
/// <param name="BreachId">The network breach the entry is part of.</param>
/// <param name="Failure">How a failed challenge ended.</param>
/// <param name="CharacterLevel">The level the character played the challenge with, before the plug.</param>
/// <param name="OldLevel">The target's own level before a character encrypted it.</param>
/// <param name="NewLevel">The level that character gave the target.</param>
public sealed record HackingLogEntry(
    Guid EntryId,
    DateTimeOffset OccurredAtUtc,
    HackingLogEntryKind Kind,
    HackingLogCharacter? Character,
    string? AdministratorName,
    HackingTarget Target,
    string TargetName,
    string? NetworkName,
    Guid? DeviceId,
    string? DeviceName,
    Guid? BreachId,
    Guid? ChallengeId,
    ChallengeFailure? Failure,
    int? Difficulty,
    int? CharacterLevel,
    string? PlugName,
    int? OldLevel,
    int? NewLevel);
