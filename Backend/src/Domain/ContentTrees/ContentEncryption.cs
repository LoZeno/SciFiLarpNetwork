namespace SciFiLarpNetwork.Backend.Domain.ContentTrees;

/// <summary>A character raised a node's level by encrypting it (SPEC-67), and keeps what was open to them.</summary>
/// <param name="OpenNodeIds">The node, and everything inside it that was open to the character at that moment.</param>
public sealed record ContentEncryption(Guid CharacterId, Guid[] OpenNodeIds);
