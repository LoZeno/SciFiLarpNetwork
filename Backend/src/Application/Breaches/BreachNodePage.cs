namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>One page of the nodes of a breached network, by label, an inbox before the Storage of the same label.</summary>
/// <param name="TotalCount">How many nodes the search found on all pages.</param>
public sealed record BreachNodePage(IReadOnlyList<BreachNode> Nodes, int PageNumber, int PageCount, int TotalCount);
