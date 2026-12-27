using System.Globalization;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.PlugCards;

/// <param name="Uses">The number of uses of a limited plug; <see langword="null"/> for the other plugs.</param>
/// <param name="QrSvg">The code drawn as an SVG QR image.</param>
internal sealed record TemplatePlugCard(
    string Name,
    string Kind,
    string Strength,
    string UsageMode,
    int? Uses,
    string Code,
    string QrSvg)
{
    public static TemplatePlugCard From(PlugCard card, PlugCardTexts texts, string qrSvg) =>
        new(card.Name,
            texts.Kinds.GetValueOrDefault(card.Power.Kind, string.Empty),
            StrengthOf(card.Power, texts),
            texts.UsageModes.GetValueOrDefault(card.UsageMode, string.Empty),
            card.UsageMode == PlugUsageMode.Limited ? card.RemainingUses : null,
            card.Code,
            qrSvg);

    private static string StrengthOf(PlugPower power, PlugCardTexts texts)
    {
        var culture = CultureInfo.GetCultureInfo(texts.Language);
        return power.Kind == PlugKind.Guarantee
            ? string.Format(culture, texts.GuaranteeStrength, power.Level)
            : string.Format(culture, texts.BoostStrength, power.BoostLevels?.ToString("0.##", culture), power.CeilingDifficulty);
    }
}
