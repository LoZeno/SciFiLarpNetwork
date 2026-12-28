using SciFiLarpNetwork.Backend.Application.CharacterCards;

namespace SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;

/// <summary>Prints the cards of hacking plugs, with the plug-card template in use.</summary>
public interface IPlugCardPrintService
{
    /// <summary>The most cards one request can print.</summary>
    const int MaxCards = 200;

    /// <summary>The code printed on previews; it is no plug's code.</summary>
    const string SampleCode = "XXXX-XXXX-XXXX-XXXX";

    /// <summary>
    /// Makes a new code for each plug, prints the cards, and only then saves the codes, which replace the plugs' previous
    /// ones. When printing fails nothing is saved.
    /// </summary>
    /// <param name="plugIds">The plugs to print, in print order; a repeated identifier is printed once.</param>
    /// <exception cref="CardRenderingException">The cards could not be printed; no code changed.</exception>
    Task<PlugCardPrintResult> PrintAsync(IReadOnlyList<Guid> plugIds, PlugCardTexts texts,
        CancellationToken cancellationToken = default);

    /// <summary>Prints the same cards with <see cref="SampleCode"/> and changes nothing.</summary>
    /// <exception cref="CardRenderingException">The cards could not be printed.</exception>
    Task<PlugCardPrintResult> PreviewAsync(IReadOnlyList<Guid> plugIds, PlugCardTexts texts,
        CancellationToken cancellationToken = default);
}
