namespace SciFiLarpNetwork.Management.ViewModels.Datapads;

/// <summary>A place a folder or file can go: a folder, shown with its path, or the top of the datapad.</summary>
/// <param name="FolderId">The folder; <see langword="null"/> for the top of the datapad.</param>
public sealed record DatapadFolderChoice(Guid? FolderId, string DisplayName)
{
    public override string ToString() => DisplayName;
}
