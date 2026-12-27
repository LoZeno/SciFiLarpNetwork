using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api.HackingPlugs;

namespace SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

/// <summary>One plug row: its localized texts, and the links and actions the API offers for it.</summary>
public sealed record HackingPlugListItem(
    SirenSubEntity Resource,
    HackingPlugProperties Plug,
    string Name,
    string Kind,
    string Power,
    string UsageMode,
    string RemainingUses)
{
    /// <summary>The whole row in one line, for screen readers.</summary>
    public string DisplayName => $"{Name}, {Kind}, {Power}, {UsageMode}, {RemainingUses}";
}
