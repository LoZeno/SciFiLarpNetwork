using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCards;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceCards;

/// <summary>Renders ingredient cards and substance cards; the document's card kind picks the shape of the card data.</summary>
internal sealed class TypstSubstanceCardRenderer(TypstRenderer typst) : ISubstanceCardRenderer
{
    public Task<byte[]> RenderAsync(SubstanceCardDocument document, byte[] templateSource,
        CancellationToken cancellationToken = default) =>
        document.Kind == SubstanceCardKind.Ingredient
            ? typst.RenderAsync(
                new TemplateSubstanceDocument<TemplateIngredientCard>(
                    document.Language,
                    document.Labels,
                    [.. document.Cards.Select(card => TemplateIngredientCard.From(card, UseMode(document, card), QrSvg(card)))]),
                templateSource,
                cancellationToken)
            : typst.RenderAsync(
                new TemplateSubstanceDocument<TemplateSubstanceCard>(
                    document.Language,
                    document.Labels,
                    [.. document.Cards.Select(card => TemplateSubstanceCard.From(card, UseMode(document, card), QrSvg(card)))]),
                templateSource,
                cancellationToken);

    private static string UseMode(SubstanceCardDocument document, SubstanceCard card) =>
        document.UseModes.GetValueOrDefault(card.UseMode, card.UseMode.ToString());

    private static string QrSvg(SubstanceCard card) => TypstRenderer.QrSvg(card.QrCode);
}
