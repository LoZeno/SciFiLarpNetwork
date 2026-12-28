namespace SciFiLarpNetwork.Backend.Domain.ContentTrees;

/// <summary>A won challenge against a folder or file, or against the tree itself.</summary>
/// <param name="Version">The version of the tree whose level was beaten.</param>
public sealed record ContentNodeHack(Guid NodeId, long Version);
