namespace SciFiLarpNetwork.Backend.Domain.ContentTrees;

/// <summary>How a node opens, by the gate rule of SPEC-37.</summary>
/// <param name="InheritedLevel">The level its parent opens at: the parent folder's opening level, or the root level.</param>
/// <param name="IsGate">Whether its own level is higher than <paramref name="InheritedLevel"/>, so it needs its own hack.</param>
public sealed record ContentNodeGate(Guid NodeId, int InheritedLevel, bool IsGate);
