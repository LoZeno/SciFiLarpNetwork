using SciFiLarpNetwork.Backend.Application.CharacterCards;

namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>Turns ingredient cards or substance cards into a printable PDF.</summary>
public interface ISubstanceCardRenderer
{
    /// <param name="templateSource">The Typst template source of the document's card kind, UTF-8 encoded.</param>
    /// <returns>The PDF bytes.</returns>
    /// <exception cref="CardTemplateException">Typst could not make the PDF from <paramref name="templateSource"/>.</exception>
    /// <exception cref="CardRenderingException">Typst could not be run.</exception>
    Task<byte[]> RenderAsync(SubstanceCardDocument document, byte[] templateSource, CancellationToken cancellationToken = default);
}
