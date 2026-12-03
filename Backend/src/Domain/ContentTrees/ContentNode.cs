namespace SciFiLarpNetwork.Backend.Domain.ContentTrees;

/// <summary>A folder or file of a content tree, as the tree rules see it.</summary>
/// <param name="ParentId">The folder holding the node; <see langword="null"/> at the top of the tree.</param>
/// <param name="NormalizedName">The name in its <see cref="ContentTree.Normalize"/> form.</param>
/// <param name="Level">The node's own protection level; 0 means not protected.</param>
public sealed record ContentNode(Guid Id, ContentNodeKind Kind, Guid? ParentId, string NormalizedName, int Level);
