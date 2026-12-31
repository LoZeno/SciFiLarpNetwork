namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <param name="TargetId">The target of the hacking challenge.</param>
/// <param name="IsLocked">Whether planting a story needs a won challenge first.</param>
/// <param name="Level">How hard that challenge is, only while the game settings show levels to hackers (SPEC-26).</param>
public sealed record BreachPlantingProperties(
    Guid TargetId,
    bool IsLocked,
    int? Level,
    int MaximumTitleLength,
    int MaximumBodyLength,
    int MaximumBylineLength);
