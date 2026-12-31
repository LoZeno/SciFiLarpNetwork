using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Domain.Breaches;

/// <summary>Something inside an inbox or a Storage that a hacker opened or copied, as it was at that moment.</summary>
/// <param name="NodeId">The inbox or the Storage that holds it.</param>
/// <param name="NodeLabel">The node's address as the hacker saw it.</param>
/// <param name="ItemId">For a message, its place: one view of one inbox.</param>
/// <param name="Name">What the hacker saw it called. A message goes by its other side and its time, never by its title.</param>
/// <param name="TargetName">The name with the node and its character, for the hacking log.</param>
/// <param name="Level">Its own level, without those of what holds it.</param>
public sealed record BreachedItem(
    HackingTarget Target,
    Guid ItemId,
    Guid NodeId,
    string NodeLabel,
    string Name,
    string TargetName,
    int Level);
