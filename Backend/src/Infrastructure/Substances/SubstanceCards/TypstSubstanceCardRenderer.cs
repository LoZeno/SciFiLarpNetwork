using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCards;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceCards;

/// <summary>Renders ingredient cards and substance cards; both kinds have the same card data.</summary>
internal sealed class TypstSubstanceCardRenderer(TypstRenderer typst) : ISubstanceCardRenderer
{
    public Task<byte[]> RenderAsync(SubstanceCardDocument document, byte[] templateSource,
        CancellationToken cancellationToken = default) =>
        typst.RenderAsync(
            new TemplateSubstanceDocument(
                document.Language,
                document.Labels,
                [.. document.Cards.Select(card =>
                    TemplateSubstanceCard.From(card, Role(document, card), UseMode(document, card),
                        TypstRenderer.QrSvg(card.QrCode)))]),
            templateSource,
            cancellationToken);

    private static string Role(SubstanceCardDocument document, SubstanceCard card) =>
        document.Roles.GetValueOrDefault(card.Role, card.Role.ToString());

    private static string UseMode(SubstanceCardDocument document, SubstanceCard card) =>
        document.UseModes.GetValueOrDefault(card.UseMode, card.UseMode.ToString());
}
