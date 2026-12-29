using SciFiLarpNetwork.Backend.Application.Copies;
using Marten;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Copies;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

/// <summary>
/// Substance cards, printed by the shared <see cref="CopyPrinter{TSubject,TRefusal}"/>. A substance's role never
/// changes, so its card kind never changes either, and every copy of one print reprints on the same card kind; a
/// selection of two card kinds is refused, and so is an archived substance for new cards.
/// </summary>
internal sealed class SubstancePrintService(AttributedSessionFactory sessions, TimeProvider timeProvider) : ISubstancePrintService
{
    private static readonly PrintRules<SubstanceDocument, SubstanceOutcome> Rules = new(
        CopySubjectKind.Substance,
        ISubstancePrintService.MaxCards,
        ISubstancePrintService.MaxCopiesPerSubstance,
        ISubstancePrintService.SampleQrCode,
        substance => substance.Id,
        RefuseNew: substances => IsMixed(substances) ? SubstanceOutcome.MixedCardKinds
            : substances.Any(substance => substance.IsArchived) ? SubstanceOutcome.SubstanceArchived
            : null,
        RefuseExisting: substances => IsMixed(substances) ? SubstanceOutcome.MixedCardKinds : null);

    private readonly CopyPrinter<SubstanceDocument, SubstanceOutcome> printer = new(sessions, timeProvider, Rules);

    /// <remarks>Once the print is saved, a cancelled card build must not look like a failed print.</remarks>
    public async Task<SubstanceResult<SubstanceCardSet>> PrintAsync(Guid printId, IReadOnlyList<Guid> substanceIds,
        int copiesPerSubstance, CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.PrintAsync(printId, substanceIds, copiesPerSubstance, cancellationToken),
            CancellationToken.None);

    public async Task<SubstanceResult<SubstanceCardSet>> ReprintAsync(IReadOnlyList<Guid> copyIds,
        CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.ReprintAsync(copyIds, cancellationToken), cancellationToken);

    public async Task<SubstanceResult<SubstanceCardSet>> ReprintPrintAsync(Guid printId,
        CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.ReprintPrintAsync(printId, cancellationToken), cancellationToken);

    /// <remarks>Once the print is saved, a cancelled card build must not look like a failed print.</remarks>
    public async Task<SubstanceResult<SubstanceCardSet>> PrintLinesAsync(Guid printId, IReadOnlyList<PrintLine> lines, Guid larpEventId,
        CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.PrintLinesAsync(printId, lines, larpEventId, cancellationToken),
            CancellationToken.None);

    /// <remarks>Once the print is saved, a cancelled card build must not look like a failed print.</remarks>
    public async Task<SubstanceResult<SubstanceCardSet>> PrintProductsAsync(Guid printId, IReadOnlyList<Guid> productIds,
        CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.PrintProductsAsync(printId, productIds, null, cancellationToken), CancellationToken.None);

    public async Task<SubstanceResult<SubstanceCardSet>> PreviewLinesAsync(IReadOnlyList<PrintLine> lines,
        CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.PreviewLinesAsync(lines, cancellationToken), cancellationToken);

    public async Task<SubstanceResult<SubstanceCardSet>> PreviewAsync(IReadOnlyList<Guid> substanceIds, int copiesPerSubstance,
        CancellationToken cancellationToken = default) =>
        await ToResultAsync(await printer.PreviewAsync(substanceIds, copiesPerSubstance, cancellationToken), cancellationToken);

    private static bool IsMixed(IEnumerable<SubstanceDocument> substances) =>
        substances.Select(substance => SubstanceCardKinds.For(substance.Role)).Distinct().Skip(1).Any();

    private async Task<SubstanceResult<SubstanceCardSet>> ToResultAsync(PrintOutcome<SubstanceDocument, SubstanceOutcome> outcome,
        CancellationToken cancellationToken)
    {
        if (outcome.Cards is not { } cards)
        {
            return outcome.Refusal is { } refusal
                ? SubstanceResult<SubstanceCardSet>.Failure(refusal)
                : SubstanceResult<SubstanceCardSet>.Unknown(outcome.Failure!.Value.ToSubstanceOutcome(), outcome.UnknownIds);
        }

        var types = await TypeNamesAsync(cards.Select(card => card.Subject), cancellationToken);
        return SubstanceResult<SubstanceCardSet>.Success(new SubstanceCardSet(
            SubstanceCardKinds.For(cards[0].Subject.Role),
            [.. cards.Select(card => ToCard(card.Subject, types, card.QrCode))]));
    }

    private async Task<IReadOnlyDictionary<Guid, string>> TypeNamesAsync(IEnumerable<SubstanceDocument> substances,
        CancellationToken cancellationToken)
    {
        Guid[] typeIds = [.. substances.Select(substance => substance.SubstanceTypeId).Distinct()];
        if (typeIds.Length == 0)
        {
            return new Dictionary<Guid, string>();
        }

        await using var query = sessions.QuerySession();
        return (await query.LoadManyAsync<SubstanceTypeDocument>(cancellationToken, typeIds))
            .ToDictionary(type => type.Id, type => type.Name);
    }

    private static SubstanceCard ToCard(SubstanceDocument substance, IReadOnlyDictionary<Guid, string> types, string qrCode) =>
        new(
            types.GetValueOrDefault(substance.SubstanceTypeId, string.Empty),
            substance.Name,
            substance.Role,
            qrCode,
            substance.UseMode,
            substance.Description,
            substance.Effect,
            substance.Efficacy,
            substance.ExpiresOn,
            substance.IsArchived);
}
