namespace SciFiLarpNetwork.Management.ViewModels.PersonalFiles;

/// <summary>A character found by the search, with the resource that links to its Storages.</summary>
public sealed record PersonalFilesCharacterChoice(Guid CharacterId, string Href, string DisplayName)
{
    public override string ToString() => DisplayName;
}
