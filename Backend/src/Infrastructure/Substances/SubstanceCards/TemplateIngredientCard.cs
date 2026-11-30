using SciFiLarpNetwork.Backend.Application.Substances;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceCards;

/// <param name="UseMode">The localized name of the use mode.</param>
/// <param name="QrSvg">The QR code drawn as an SVG image.</param>
internal sealed record TemplateIngredientCard(
    string SubstanceType,
    string Name,
    string QrCode,
    string QrSvg,
    string UseMode,
    string? Description,
    DateOnly? ExpiresOn,
    bool IsArchived)
{
    public static TemplateIngredientCard From(SubstanceCard card, string useMode, string qrSvg) =>
        new(card.SubstanceType, card.Name, card.QrCode, qrSvg, useMode, card.Description, card.ExpiresOn, card.IsArchived);
}
