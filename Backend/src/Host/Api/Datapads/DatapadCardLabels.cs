using SciFiLarpNetwork.Backend.Localization.Text;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <summary>
/// The labels a datapad-card template prints, in the request language. The names are part of the template data contract
/// documented in docs/architecture/datapad-cards.md; each is localized from the <c>datapadCards.</c> key of the same name.
/// </summary>
public static class DatapadCardLabels
{
    public static readonly IReadOnlyList<string> Names = ["documentTitle", "datapad", "accessCode", "description"];

    public static IReadOnlyDictionary<string, string> Localize(IApplicationText text) =>
        Names.ToDictionary(name => name, name => text.GetLocalizedText($"datapadCards.{name}"), StringComparer.Ordinal);
}
