namespace SciFiLarpNetwork.Management.ViewModels.ContentTrees;

public sealed record ContentTreeSortChoice(ContentTreeSort Sort, string DisplayName)
{
    public override string ToString() => DisplayName;
}
