using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>A node that is open to the hacker right now, with the breach that opened it.</summary>
internal sealed record OpenNode(ReachableNode Node, BreachDocument Breach);
