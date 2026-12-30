namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <param name="Refusal"><see langword="null"/> when the node is open.</param>
/// <param name="Node">The open node; <see langword="null"/> after any refusal.</param>
public sealed record BreachNodeResult(BreachNodeRefusal? Refusal, BreachNode? Node = null);
