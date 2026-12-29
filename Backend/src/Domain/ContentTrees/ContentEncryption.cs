namespace SciFiLarpNetwork.Backend.Domain.ContentTrees;

/// <summary>A character raised a node's level by encrypting it (SPEC-67), and keeps what was open to them.</summary>
/// <param name="OpenNodeIds">The node, and everything inside it that was open to the character at that moment.</param>
/// <param name="PassedNodeIds">
/// Those of <paramref name="OpenNodeIds"/> with <see cref="ContentNodeAccess.IsPassed"/> at that moment. A hack that ends
/// later leaves no other trace.
/// </param>
public sealed record ContentEncryption(Guid CharacterId, Guid[] OpenNodeIds, Guid[] PassedNodeIds);
