namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>Substances as players identify them (WEBFORM-20, WEBFORM-21).</summary>
public interface ISubstanceIdentificationService
{
    /// <summary>
    /// Finds the substance on a scanned card, with its current details, if the character's skills let it read the
    /// substance's role. Deactivated cards and cards of archived substances are identified too.
    /// </summary>
    /// <param name="code">The text the scanner read, which may be anything.</param>
    Task<SubstanceIdentificationResult> IdentifyAsync(Guid characterId, string? code,
        CancellationToken cancellationToken = default);
}
