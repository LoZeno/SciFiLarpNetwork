using SciFiLarpNetwork.Backend.Domain.BreachAlerts;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Application.BreachAlerts;

/// <summary>A thing that a defender tracked down. It never holds a character's name, a message's title or any text.</summary>
/// <param name="NodeLabel">The label of the inbox or Storage it is in, when it is in one.</param>
/// <param name="Actions">Each kind of action the hacker did to it, with its last time.</param>
public sealed record BreachFinding(
    HackingTarget Target,
    string? NodeLabel,
    string Name,
    IReadOnlyList<HackedThingAction> Actions,
    DateTimeOffset FoundAtUtc);
