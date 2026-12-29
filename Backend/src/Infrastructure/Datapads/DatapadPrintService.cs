using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>
/// Datapad cards, printed by the shared <see cref="CopyPrinter{TSubject,TRefusal}"/>. An archived datapad is refused for
/// new cards; reprints of archived datapads are allowed.
/// </summary>
internal sealed class DatapadPrintService(AttributedSessionFactory sessions, TimeProvider timeProvider) : IDatapadPrintService
{
    private static readonly PrintRules<DatapadDocument, DatapadOutcome> Rules = new(
        CopySubjectKind.Datapad,
        IDatapadPrintService.MaxCards,
        IDatapadPrintService.MaxCopiesPerDatapad,
        IDatapadPrintService.SampleQrCode,
        datapad => datapad.Id,
        RefuseNew: datapads => datapads.Any(datapad => datapad.IsArchived) ? DatapadOutcome.DatapadArchived : null,
        RefuseExisting: _ => null);

    private readonly CopyPrinter<DatapadDocument, DatapadOutcome> printer = new(sessions, timeProvider, Rules);

    public async Task<DatapadResult<IReadOnlyList<DatapadCard>>> PrintAsync(Guid printId, IReadOnlyList<Guid> datapadIds,
        int copiesPerDatapad, CancellationToken cancellationToken = default) =>
        ToResult(await printer.PrintAsync(printId, datapadIds, copiesPerDatapad, cancellationToken));

    public async Task<DatapadResult<IReadOnlyList<DatapadCard>>> ReprintAsync(IReadOnlyList<Guid> copyIds,
        CancellationToken cancellationToken = default) =>
        ToResult(await printer.ReprintAsync(copyIds, cancellationToken));

    public async Task<DatapadResult<IReadOnlyList<DatapadCard>>> ReprintPrintAsync(Guid printId,
        CancellationToken cancellationToken = default) =>
        ToResult(await printer.ReprintPrintAsync(printId, cancellationToken));

    public async Task<DatapadResult<IReadOnlyList<DatapadCard>>> PrintLinesAsync(Guid printId, IReadOnlyList<PrintLine> lines, Guid larpEventId,
        CancellationToken cancellationToken = default) =>
        ToResult(await printer.PrintLinesAsync(printId, lines, larpEventId, cancellationToken));

    public async Task<DatapadResult<IReadOnlyList<DatapadCard>>> PrintProductsAsync(Guid printId, IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        ToResult(await printer.PrintProductsAsync(printId, productIds,
            (session, products, now, token) => session.StartEmptyDatapadsAsync(products, now, token), cancellationToken));

    public async Task<DatapadResult<IReadOnlyList<DatapadCard>>> PreviewLinesAsync(IReadOnlyList<PrintLine> lines,
        CancellationToken cancellationToken = default) =>
        ToResult(await printer.PreviewLinesAsync(lines, cancellationToken));

    public async Task<DatapadResult<IReadOnlyList<DatapadCard>>> PreviewAsync(IReadOnlyList<Guid> datapadIds,
        int copiesPerDatapad, CancellationToken cancellationToken = default) =>
        ToResult(await printer.PreviewAsync(datapadIds, copiesPerDatapad, cancellationToken));

    private static DatapadResult<IReadOnlyList<DatapadCard>> ToResult(PrintOutcome<DatapadDocument, DatapadOutcome> outcome) =>
        outcome.Cards is { } cards
            ? DatapadResult<IReadOnlyList<DatapadCard>>.Success(
                [.. cards.Select(card => ToCard(card.Subject, card.QrCode))])
            : outcome.Refusal is { } refusal
                ? DatapadResult<IReadOnlyList<DatapadCard>>.Failure(refusal)
                : DatapadResult<IReadOnlyList<DatapadCard>>.Unknown(outcome.Failure!.Value.ToDatapadOutcome(),
                    outcome.UnknownIds);

    private static DatapadCard ToCard(DatapadDocument datapad, string qrCode) =>
        new(datapad.Name, datapad.AccessCode, datapad.Description, qrCode, datapad.IsArchived);
}
