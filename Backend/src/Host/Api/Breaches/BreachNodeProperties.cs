using SciFiLarpNetwork.Backend.Domain.Breaches;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>A node as the hacker sees it. It says nothing about its character.</summary>
/// <param name="Label">The address in the list, and the title of the open node.</param>
/// <param name="IsProtected">Whether opening it takes a won challenge.</param>
/// <param name="IsOpen">Whether the hacker has opened it in this breach.</param>
/// <param name="ProtectionLevel">The level, only while the game settings show levels to hackers (SPEC-26).</param>
/// <param name="CooldownSeconds">The wait before the next try on the node; left out for no wait.</param>
public sealed record BreachNodeProperties(
    Guid NodeId,
    BreachNodeKind Kind,
    string Label,
    bool IsProtected,
    bool IsOpen,
    int? ProtectionLevel,
    int? CooldownSeconds);
