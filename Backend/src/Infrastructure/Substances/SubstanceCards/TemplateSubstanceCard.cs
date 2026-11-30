using SciFiLarpNetwork.Backend.Application.Substances;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceCards;

/// <param name="UseMode">The localized name of the use mode.</param>
/// <param name="QrSvg">The QR code drawn as an SVG image.</param>
internal sealed record TemplateSubstanceCard(
    string SubstanceType,
    string Name,
    string QrCode,
    string QrSvg,
    string UseMode,
    string? Description,
    string? Effect,
    int Efficacy,
    DateOnly? ExpiresOn,
    bool IsArchived)
{
    public static TemplateSubstanceCard From(SubstanceCard card, string useMode, string qrSvg) =>
        new(card.SubstanceType, card.Name, card.QrCode, qrSvg, useMode, card.Description, card.Effect, card.Efficacy,
            card.ExpiresOn, card.IsArchived);
}
