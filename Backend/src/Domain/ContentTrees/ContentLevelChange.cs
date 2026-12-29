namespace SciFiLarpNetwork.Backend.Domain.ContentTrees;

/// <summary>A change that can open or close a lock: a node added, moved, removed, or given another level.</summary>
/// <param name="Version">The version of the tree the change made; changes of one tree have rising versions.</param>
/// <param name="NodeId">The folder or file, or the tree itself, whose level is that of its top.</param>
/// <param name="ParentId">The folder holding the node; <see langword="null"/> at the top, and for the tree itself.</param>
/// <param name="Level">The node's own level after the change.</param>
public sealed record ContentLevelChange(long Version, Guid NodeId, Guid? ParentId, int Level, bool IsRemoved = false)
{
    /// <summary>Who gave the level, when a character encrypted the node; <see langword="null"/> for any other change.</summary>
    public ContentEncryption? Encryption { get; init; }
}
