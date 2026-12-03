using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadCards;

/// <param name="QrSvg">The QR code drawn as an SVG image.</param>
internal sealed record TemplateDatapadCard(
    string Name,
    string AccessCode,
    string? Description,
    string QrCode,
    string QrSvg,
    bool IsArchived)
{
    public static TemplateDatapadCard From(DatapadCard card, string qrSvg) =>
        new(card.Name, card.AccessCode, card.Description, card.QrCode, qrSvg, card.IsArchived);
}
