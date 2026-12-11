using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCards;

namespace SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardTemplate;

internal sealed class TypstAccessCardRenderer(TypstRenderer typst) : IAccessCardRenderer
{
    public Task<byte[]> RenderAsync(AccessCardDocument document, byte[] templateSource,
        CancellationToken cancellationToken = default) =>
        typst.RenderAsync(
            new TemplateAccessCardDocument(
                document.Language,
                document.Labels,
                [.. document.Cards.Select(card => TemplateAccessCard.From(card, TypstRenderer.QrSvg(card.AccessCode)))]),
            templateSource,
            cancellationToken);
}
