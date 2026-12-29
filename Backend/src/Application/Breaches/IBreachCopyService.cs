using SciFiLarpNetwork.Backend.Application.Datapads;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <summary>Copies what is open in a breach to the datapad chosen for it (SPEC-68).</summary>
public interface IBreachCopyService
{
    /// <returns>The datapad that took the copy.</returns>
    /// <remarks>Without a chosen datapad the answer is <see cref="DatapadReaderOutcome.NoLongerWorks"/>.</remarks>
    Task<DatapadReaderResult<BreachDatapad>> CopyAsync(OpenBreach breach, BreachCopyRequest request,
        CancellationToken cancellationToken = default);
}
