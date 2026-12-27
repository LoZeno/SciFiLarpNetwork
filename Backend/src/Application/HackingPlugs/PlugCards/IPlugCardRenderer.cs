using SciFiLarpNetwork.Backend.Application.CharacterCards;

namespace SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;

/// <summary>Turns hacking plug cards into a printable PDF.</summary>
public interface IPlugCardRenderer
{
    /// <param name="templateSource">The Typst template source, UTF-8 encoded.</param>
    /// <returns>The PDF bytes.</returns>
    /// <exception cref="CardTemplateException">Typst could not make the PDF from <paramref name="templateSource"/>.</exception>
    /// <exception cref="CardRenderingException">Typst could not be run.</exception>
    Task<byte[]> RenderAsync(PlugCardDocument document, byte[] templateSource, CancellationToken cancellationToken = default);
}
