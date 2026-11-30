using SciFiLarpNetwork.Backend.Application.CharacterCards;

namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>Turns ingredient cards or substance cards into a printable PDF with the default template of their kind.</summary>
public interface ISubstanceCardRenderer
{
    /// <returns>The PDF bytes.</returns>
    /// <exception cref="CardRenderingException">Typst could not make the PDF.</exception>
    Task<byte[]> RenderAsync(SubstanceCardDocument document, CancellationToken cancellationToken = default);
}
