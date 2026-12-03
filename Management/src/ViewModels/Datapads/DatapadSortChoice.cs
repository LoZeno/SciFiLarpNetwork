using SciFiLarpNetwork.Management.ViewModels.ContentTrees;

namespace SciFiLarpNetwork.Management.ViewModels.Datapads;

public sealed record DatapadSortChoice(ContentTreeSort Sort, string DisplayName)
{
    public override string ToString() => DisplayName;
}
