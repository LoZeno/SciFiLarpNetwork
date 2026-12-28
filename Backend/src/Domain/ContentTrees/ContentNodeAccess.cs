namespace SciFiLarpNetwork.Backend.Domain.ContentTrees;

/// <summary>How one character meets a node whose parent is open to them.</summary>
/// <param name="Level">The node's own level, which is the difficulty of its challenge while it is locked.</param>
/// <param name="EffectiveLevel">The highest level on the path from the top of the tree to the node.</param>
public sealed record ContentNodeAccess(bool IsOpen, int Level, int EffectiveLevel);
