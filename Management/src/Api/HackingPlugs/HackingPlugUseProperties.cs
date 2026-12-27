namespace SciFiLarpNetwork.Management.Api.HackingPlugs;

internal sealed record HackingPlugUseProperties(
    DateTimeOffset UsedAtUtc,
    Guid CharacterId,
    string CharacterName,
    string Target,
    Guid ChallengeId,
    string Kind);
