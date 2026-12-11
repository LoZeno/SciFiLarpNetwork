using SciFiLarpNetwork.Backend.Localization.Text;

namespace SciFiLarpNetwork.Backend.Api.AccessCards;

/// <summary>
/// The labels an access-card template prints, in the request language. The names are part of the template data contract
/// documented in docs/architecture/access-cards.md; each is localized from the <c>accessCards.</c> key of the same name.
/// </summary>
public static class AccessCardLabels
{
    public static readonly IReadOnlyList<string> Names = ["documentTitle", "card", "validity", "accessCode"];

    public static IReadOnlyDictionary<string, string> Localize(IApplicationText text) =>
        Names.ToDictionary(name => name, name => text.GetLocalizedText($"accessCards.{name}"), StringComparer.Ordinal);
}
