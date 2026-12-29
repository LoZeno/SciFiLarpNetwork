using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>The datapad a hacker chose for the copies of a breach (SPEC-68).</summary>
public interface IBreachDatapadService
{
    /// <returns><see langword="null"/> until one is chosen.</returns>
    Task<BreachDatapad?> FindChosenAsync(OpenBreach breach, CancellationToken cancellationToken = default);

    /// <summary>
    /// Chooses the datapad of a scanned card or a typed access code, by the rules of WEBFORM-17. Whether it can take a copy
    /// is checked at every copy.
    /// </summary>
    Task<DatapadReaderResult<BreachDatapad>> ChooseAsync(OpenBreach breach, string? code,
        CancellationToken cancellationToken = default);
}
