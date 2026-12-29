using SciFiLarpNetwork.Backend.Application.Copies;

namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>Collects the datapad cards to print. Only the prints save anything: they create the copies.</summary>
public interface IDatapadPrintService
{
    /// <summary>The most cards one request can print.</summary>
    const int MaxCards = 200;

    /// <summary>The most copies of each datapad one print can make.</summary>
    const int MaxCopiesPerDatapad = 50;

    /// <summary>The fixed QR code printed on previews; it belongs to no copy.</summary>
    const string SampleQrCode = "00000000000000000000000000000000";

    /// <summary>
    /// Creates <paramref name="copiesPerDatapad"/> new active copies of every datapad, in the requested order, each with a
    /// new QR code. Archived datapads are refused. Sending the same <paramref name="printId"/> again with the same
    /// datapads in the same order and the same count returns the cards of the copies already made; with different content
    /// it reports <see cref="DatapadOutcome.PrintIdInUse"/>.
    /// </summary>
    Task<DatapadResult<IReadOnlyList<DatapadCard>>> PrintAsync(Guid printId, IReadOnlyList<Guid> datapadIds,
        int copiesPerDatapad, CancellationToken cancellationToken = default);

    /// <summary>The cards of existing copies, in the requested order, with their own QR codes. Saves nothing.</summary>
    Task<DatapadResult<IReadOnlyList<DatapadCard>>> ReprintAsync(IReadOnlyList<Guid> copyIds,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// The cards of every copy an earlier print made, in print order. Saves nothing; <see cref="DatapadOutcome.NotFound"/>
    /// when no datapad print has this identifier.
    /// </summary>
    Task<DatapadResult<IReadOnlyList<DatapadCard>>> ReprintPrintAsync(Guid printId, CancellationToken cancellationToken = default);

    /// <summary>The cards a print would make, with <see cref="SampleQrCode"/>. Saves nothing.</summary>
    Task<DatapadResult<IReadOnlyList<DatapadCard>>> PreviewAsync(IReadOnlyList<Guid> datapadIds, int copiesPerDatapad,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates new active copies of each datapad with its own number of copies, in the requested order, for the print list
    /// of <paramref name="larpEventId"/>, with the same limits as a print. Sending the same <paramref name="printId"/>
    /// again with the same lines and event returns the cards of the copies already made; with different content it
    /// reports <see cref="DatapadOutcome.PrintIdInUse"/>.
    /// </summary>
    Task<DatapadResult<IReadOnlyList<DatapadCard>>> PrintLinesAsync(Guid printId, IReadOnlyList<PrintLine> lines, Guid larpEventId,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Creates a new empty datapad for each workbench product that makes one, prints its card, and marks the products as
    /// printed, in the requested order; all or nothing (SPEC-72). An archived item still prints, because the player already
    /// paid for it. Sending the same <paramref name="printId"/> again with the same products returns the cards already
    /// made; with different ones it reports <see cref="DatapadOutcome.PrintIdInUse"/>.
    /// </summary>
    Task<DatapadResult<IReadOnlyList<DatapadCard>>> PrintProductsAsync(Guid printId, IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default);

    /// <summary>The cards <see cref="PrintLinesAsync"/> would make, with <see cref="SampleQrCode"/>. Saves nothing.</summary>
    Task<DatapadResult<IReadOnlyList<DatapadCard>>> PreviewLinesAsync(IReadOnlyList<PrintLine> lines, CancellationToken cancellationToken = default);
}
