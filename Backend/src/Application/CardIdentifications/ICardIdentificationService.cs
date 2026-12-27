using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Application.CardIdentifications;

/// <summary>
/// Item and substance cards as players identify them (WEBFORM-19, WEBFORM-20, WEBFORM-21), whose result comes only after
/// a wait the server controls (SPEC-63).
/// </summary>
public interface ICardIdentificationService
{
    /// <summary>
    /// Starts to identify a card, which replaces the character's running identification of either kind. Deactivated cards
    /// and cards of archived items and substances are identified too. The same <paramref name="requestId"/> again
    /// returns the first identification and starts nothing.
    /// </summary>
    /// <param name="cardKind">The kind of card the screen identifies; a card of another kind is refused at once.</param>
    /// <param name="code">The text the scanner read or the player typed, which may be anything.</param>
    Task<CardIdentificationAnswer> StartAsync(IdentifyingCharacter character, CopySubjectKind cardKind, Guid requestId,
        string? code, CancellationToken cancellationToken = default);

    /// <returns>The seconds left while the identification runs, and then its result.</returns>
    Task<CardIdentificationAnswer> GetAsync(IdentifyingCharacter character, CopySubjectKind cardKind,
        Guid identificationId, CancellationToken cancellationToken = default);

    /// <summary>Stops the identification if it still runs; otherwise changes nothing.</summary>
    Task StopAsync(IdentifyingCharacter character, CopySubjectKind cardKind, Guid identificationId,
        CancellationToken cancellationToken = default);
}
