namespace SciFiLarpNetwork.Management.Api.HackingLog;

/// <param name="Character">The character who acted or, in an entry nobody made, the character it is about.</param>
/// <param name="AdministratorName">The account name, when a game master acted.</param>
/// <param name="DeviceId">Set also when <paramref name="DeviceName"/> is no longer known.</param>
/// <param name="OldLevel">The target's own level before a character encrypted it.</param>
/// <param name="NewLevel">The level that character gave the target.</param>
internal sealed record HackingLogEntryProperties(
    Guid EntryId,
    DateTimeOffset OccurredAtUtc,
    string Kind,
    HackingLogCharacterProperties? Character,
    string? AdministratorName,
    string Target,
    string TargetName,
    string? NetworkName,
    Guid? DeviceId,
    string? DeviceName,
    Guid? BreachId,
    string? Failure,
    int? Difficulty,
    int? CharacterLevel,
    string? PlugName,
    int? OldLevel,
    int? NewLevel);
