namespace SciFiLarpNetwork.Backend.Application.Datapads;

/// <summary>Collects the datapad cards to print. Only <see cref="PrintAsync"/> saves anything: it creates the copies.</summary>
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
}
