namespace SciFiLarpNetwork.Backend.Domain.ContentTrees;

/// <summary>Why a folder or file cannot be placed in a tree, or removed from it.</summary>
public enum ContentTreeProblem
{
    None,

    /// <summary>The parent folder is not a current folder of the tree.</summary>
    UnknownFolder,

    /// <summary>Another current folder or file of the same folder has the same name.</summary>
    NameAlreadyUsed,

    /// <summary>A folder would be moved into itself or into a folder inside it.</summary>
    MoveIntoItself,

    /// <summary>The tree would hold more than <see cref="ContentTree.MaximumNodes"/> folders and files.</summary>
    TooManyNodes,

    /// <summary>The folder still holds current folders or files.</summary>
    FolderNotEmpty
}
