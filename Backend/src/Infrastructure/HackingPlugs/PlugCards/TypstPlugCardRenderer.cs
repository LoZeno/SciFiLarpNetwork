using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCards;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.PlugCards;

internal sealed class TypstPlugCardRenderer(TypstRenderer typst) : IPlugCardRenderer
{
    public Task<byte[]> RenderAsync(PlugCardDocument document, byte[] templateSource,
        CancellationToken cancellationToken = default) =>
        typst.RenderAsync(
            new TemplatePlugCardDocument(
                document.Texts.Language,
                document.Texts.Labels,
                [.. document.Cards.Select(card => TemplatePlugCard.From(card, document.Texts, TypstRenderer.QrSvg(card.Code)))]),
            templateSource,
            cancellationToken);
}
