using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.Items.ItemCards;

/// <param name="Code">The code to type when the QR code cannot be scanned, in groups of four.</param>
/// <param name="QrSvg">The QR code drawn as an SVG image.</param>
internal sealed record TemplateItemCard(
    string ItemType,
    string Name,
    string QrCode,
    string Code,
    string QrSvg,
    string? Description,
    string? Effect,
    int? Charges,
    DateOnly? ExpiresOn,
    bool IsArchived)
{
    public static TemplateItemCard From(ItemCard card, string qrSvg) =>
        new(card.ItemType, card.Name, card.QrCode, CopyCodes.PrintedCode(card.QrCode), qrSvg, card.Description, card.Effect,
            card.Charges, card.ExpiresOn, card.IsArchived);
}
