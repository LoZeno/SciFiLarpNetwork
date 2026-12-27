namespace SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

/// <summary>One row of a plug's use history, in localized texts.</summary>
public sealed record HackingPlugUseListItem(string UsedAt, string Character, string Target, string Kind, string Challenge)
{
    /// <summary>The whole row in one line, for screen readers.</summary>
    public string DisplayName => $"{UsedAt}, {Character}, {Target}, {Kind}, {Challenge}";
}
