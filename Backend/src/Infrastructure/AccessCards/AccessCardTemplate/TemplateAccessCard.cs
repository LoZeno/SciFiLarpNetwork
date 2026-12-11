using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.CharacterCards;

namespace SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardTemplate;

/// <param name="QrSvg">The access code drawn as an SVG QR image.</param>
internal sealed record TemplateAccessCard(
    int CharacterNumber,
    string? Title,
    string CharacterName,
    string EventName,
    CardValidity Validity,
    string AccessCode,
    string QrSvg)
{
    public static TemplateAccessCard From(AccessCard card, string qrSvg) =>
        new(card.CharacterNumber, card.Title, card.CharacterName, card.EventName, card.Validity, card.AccessCode, qrSvg);
}
