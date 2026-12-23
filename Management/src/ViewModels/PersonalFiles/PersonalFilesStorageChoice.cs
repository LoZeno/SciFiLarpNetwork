namespace SciFiLarpNetwork.Management.ViewModels.PersonalFiles;

/// <summary>One Storage of the character, offered by its network.</summary>
/// <param name="DisplayName">The network's name, with a tag when the Storage is closed.</param>
public sealed record PersonalFilesStorageChoice(Guid NetworkId, string Href, bool IsOpen, string DisplayName)
{
    public override string ToString() => DisplayName;
}
