using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceCards;

/// <param name="Role">The localized name of the role.</param>
/// <param name="Code">The code to type when the QR code cannot be scanned, in groups of four.</param>
/// <param name="QrSvg">The QR code drawn as an SVG image.</param>
/// <param name="UseMode">The localized name of the use mode.</param>
internal sealed record TemplateSubstanceCard(
    string SubstanceType,
    string Name,
    string Role,
    string QrCode,
    string Code,
    string QrSvg,
    string UseMode,
    string? Description,
    string? Effect,
    int Efficacy,
    DateOnly? ExpiresOn,
    bool IsArchived)
{
    public static TemplateSubstanceCard From(SubstanceCard card, string role, string useMode, string qrSvg) =>
        new(card.SubstanceType, card.Name, role, card.QrCode, CopyCodes.PrintedCode(card.QrCode), qrSvg, useMode,
            card.Description, card.Effect, card.Efficacy, card.ExpiresOn, card.IsArchived);
}
