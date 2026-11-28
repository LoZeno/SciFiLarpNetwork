using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCards;

namespace SciFiLarpNetwork.Backend.Infrastructure.Items.ItemCards;

internal sealed class TypstItemCardRenderer(TypstRenderer typst) : IItemCardRenderer
{
    public Task<byte[]> RenderAsync(ItemCardDocument document, byte[] templateSource,
        CancellationToken cancellationToken = default) =>
        typst.RenderAsync(
            new TemplateItemDocument(
                document.Language,
                document.Labels,
                [.. document.Cards.Select(card => TemplateItemCard.From(card, TypstRenderer.QrSvg(card.QrCode)))]),
            templateSource,
            cancellationToken);
}
