using SciFiLarpNetwork.Backend.Application.CharacterCards;

namespace SciFiLarpNetwork.Backend.Application.AccessCards;

/// <summary>Prints network access cards of characters registered for an event, with the access-card template in use.</summary>
public interface IAccessCardPrintService
{
    /// <summary>The most cards one request can print.</summary>
    const int MaxCards = ICharacterCardService.MaxCards;

    /// <summary>The code printed on previews; no character is ever given it.</summary>
    const string SampleCode = "XXXX-XXXX-XXXX";

    /// <summary>
    /// Makes a new access code for each character at the event, prints the cards, and only then saves the codes, which
    /// replace the characters' previous codes for the event. When printing fails nothing is saved.
    /// </summary>
    /// <exception cref="CardRenderingException">The cards could not be printed; no code changed.</exception>
    Task<AccessCardPrintResult> PrintAsync(AccessCardPrintRequest request, CancellationToken cancellationToken = default);

    /// <summary>Prints the same cards with <see cref="SampleCode"/> and changes nothing.</summary>
    /// <exception cref="CardRenderingException">The cards could not be printed.</exception>
    Task<AccessCardPrintResult> PreviewAsync(AccessCardPrintRequest request, CancellationToken cancellationToken = default);
}
