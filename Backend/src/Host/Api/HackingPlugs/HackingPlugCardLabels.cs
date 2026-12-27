using System.Globalization;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Localization.Text;

namespace SciFiLarpNetwork.Backend.Api.HackingPlugs;

/// <summary>
/// The texts a plug-card template prints, in the request language. The label names are part of the template data contract
/// documented in docs/architecture/hacking-plug-cards.md; each is localized from the <c>plugCards.</c> key of the same name.
/// </summary>
public static class HackingPlugCardLabels
{
    public static readonly IReadOnlyList<string> Names = ["documentTitle", "kind", "strength", "usageMode", "uses", "code"];

    public static PlugCardTexts Localize(IApplicationText text) =>
        new(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
            Names.ToDictionary(name => name, name => text.GetLocalizedText($"plugCards.{name}"), StringComparer.Ordinal),
            LocalizeAll<PlugKind>(text),
            LocalizeAll<PlugUsageMode>(text),
            text.GetLocalizedText("hackingPlugs.guaranteePower"),
            text.GetLocalizedText("hackingPlugs.boostPower"));

    private static Dictionary<T, string> LocalizeAll<T>(IApplicationText text)
        where T : struct, Enum =>
        Enum.GetValues<T>().ToDictionary(value => value,
            value => text.GetLocalizedText($"hackingPlugs.{CamelCase(value.ToString())}"));

    private static string CamelCase(string name) => $"{char.ToLowerInvariant(name[0])}{name[1..]}";
}
