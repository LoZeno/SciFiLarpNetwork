using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCards;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadCards;

internal sealed class TypstDatapadCardRenderer(TypstRenderer typst) : IDatapadCardRenderer
{
    public Task<byte[]> RenderAsync(DatapadCardDocument document, byte[] templateSource,
        CancellationToken cancellationToken = default) =>
        typst.RenderAsync(
            new TemplateDatapadDocument(
                document.Language,
                document.Labels,
                [.. document.Cards.Select(card => TemplateDatapadCard.From(card, TypstRenderer.QrSvg(card.QrCode)))]),
            templateSource,
            cancellationToken);
}
