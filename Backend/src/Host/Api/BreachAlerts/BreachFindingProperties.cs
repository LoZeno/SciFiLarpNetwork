using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Api.BreachAlerts;

/// <param name="NodeLabel">The label of the inbox or Storage the thing is in, when it is in one.</param>
public sealed record BreachFindingProperties(
    HackingTarget Target,
    string? NodeLabel,
    string Name,
    IReadOnlyList<BreachFindingActionProperties> Actions,
    DateTimeOffset FoundAtUtc);
