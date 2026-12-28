namespace SciFiLarpNetwork.Management.ViewModels.ContentTrees;

/// <summary>One folder or file as the server lists it, flat, before it is placed in the tree.</summary>
/// <param name="ParentId">The folder it is in; <see langword="null"/> at the top of the tree.</param>
/// <param name="DisplayName">The text the tree shows, such as the name and its protection.</param>
/// <param name="IsDeleted">Whether it was deleted and is shown only so it can be found or restored.</param>
public sealed record ContentTreeEntry(
    Guid Id,
    bool IsFolder,
    Guid? ParentId,
    string Name,
    DateTimeOffset CreatedAtUtc,
    string DisplayName,
    bool IsDeleted = false);
