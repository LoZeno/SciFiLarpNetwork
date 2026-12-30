using SciFiLarpNetwork.Backend.Domain.Breaches;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>An inbox or a Storage of a breached network, as a hacker sees it: with no name of its character.</summary>
/// <param name="NodeId">The inbox's or the Storage's own random identifier.</param>
/// <param name="Label"><c>#&lt;inbox name&gt;@&lt;network code&gt;</c>, or the Storage's identifier in place of the name
/// when its character has no open inbox there.</param>
/// <param name="Level">The protection level. The hacker sees the number only while the game settings show levels.</param>
/// <param name="IsOpen">Whether the hacker has opened the node in this breach, and its level was not raised since.</param>
/// <param name="CooldownLeft">The wait before the hacker's next try on a protected node that is not open.</param>
public sealed record BreachNode(
    Guid NodeId,
    BreachNodeKind Kind,
    string Label,
    int Level = 0,
    bool IsOpen = false,
    TimeSpan? CooldownLeft = null);
