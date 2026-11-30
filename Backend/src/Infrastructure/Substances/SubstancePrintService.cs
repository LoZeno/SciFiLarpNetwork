using Marten;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceCopyEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;
using ExistingStreamIdCollisionException = Marten.Exceptions.ExistingStreamIdCollisionException;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

/// <summary>
/// A print is its own stream, started with the identifier the client chose, so a repeated print request collides with
/// the print already made. Each copy is a new stream. The printed substances are read but never appended to, so
/// printing never changes a substance; their streams are locked so a substance archived meanwhile rejects the print.
/// A substance's role never changes, so its card kind never changes either, and every copy of one print reprints on
/// the same card kind.
/// </summary>
internal sealed class SubstancePrintService(AttributedSessionFactory sessions, TimeProvider timeProvider) : ISubstancePrintService
{
    public async Task<SubstanceResult<SubstanceCardSet>> PrintAsync(Guid printId, IReadOnlyList<Guid> substanceIds,
        int copiesPerSubstance, CancellationToken cancellationToken = default)
    {
        if (printId == Guid.Empty)
        {
            return Failure(SubstanceOutcome.InvalidPrintId);
        }

        if (CheckRequest(substanceIds, copiesPerSubstance) is var invalid and not SubstanceOutcome.Succeeded)
        {
            return Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        if (await session.LoadAsync<SubstancePrintDocument>(printId, cancellationToken) is { } existing)
        {
            return await RepeatedAsync(session, existing, substanceIds, copiesPerSubstance, cancellationToken);
        }

        var (refused, substances) = await LockPrintableSubstancesAsync(session, substanceIds, cancellationToken);
        if (refused is not null)
        {
            return refused;
        }

        var now = timeProvider.GetUtcNow();
        var copies = substanceIds
            .SelectMany(substanceId => Enumerable.Range(0, copiesPerSubstance).Select(_ => (SubstanceId: substanceId, CopyId: Guid.NewGuid())))
            .ToArray();
        session.Events.StartStream<SubstancePrintDocument>(printId,
            new SubstancePrintCreated(printId, [.. substanceIds], copiesPerSubstance, [.. copies.Select(copy => copy.CopyId)], now));
        foreach (var (substanceId, copyId) in copies)
        {
            session.Events.StartStream<SubstanceCopyDocument>(copyId, new SubstanceCopyPrinted(copyId, substanceId, printId, now));
        }

        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return await AfterLostPrintAsync(printId, substanceIds, copiesPerSubstance, SubstanceOutcome.ConcurrentChange,
                    cancellationToken);
            }
        }
        catch (ExistingStreamIdCollisionException)
        {
            return await AfterLostPrintAsync(printId, substanceIds, copiesPerSubstance, SubstanceOutcome.PrintIdInUse,
                cancellationToken);
        }

        var types = await TypeNamesAsync(session, substances.Values, CancellationToken.None);
        return Success(
            [.. copies.Select(copy => ToCard(substances[copy.SubstanceId], types, ItemCopyCodes.Format(copy.CopyId)))],
            substances.Values);
    }

    public async Task<SubstanceResult<SubstanceCardSet>> ReprintAsync(IReadOnlyList<Guid> copyIds,
        CancellationToken cancellationToken = default)
    {
        if (copyIds.Count == 0)
        {
            return Failure(SubstanceOutcome.NoCopiesSelected);
        }

        if (copyIds.Count > ISubstancePrintService.MaxCards)
        {
            return Failure(SubstanceOutcome.TooManyCards);
        }

        await using var query = sessions.QuerySession();
        var copies = (await query.LoadManyAsync<SubstanceCopyDocument>(cancellationToken, [.. copyIds.Distinct()]))
            .ToDictionary(copy => copy.Id);
        Guid[] unknown = [.. copyIds.Distinct().Where(id => !copies.ContainsKey(id))];
        if (unknown.Length > 0)
        {
            return SubstanceResult<SubstanceCardSet>.Unknown(SubstanceOutcome.UnknownCopies, unknown);
        }

        return await CardsAsync(query, [.. copyIds.Select(id => (copies[id].SubstanceId, ItemCopyCodes.Format(id)))],
            cancellationToken);
    }

    public async Task<SubstanceResult<SubstanceCardSet>> ReprintPrintAsync(Guid printId, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<SubstancePrintDocument>(printId, cancellationToken) is { } print
            ? await ReprintAsync(print.CopyIds, cancellationToken)
            : Failure(SubstanceOutcome.NotFound);
    }

    public async Task<SubstanceResult<SubstanceCardSet>> PreviewAsync(IReadOnlyList<Guid> substanceIds, int copiesPerSubstance,
        CancellationToken cancellationToken = default)
    {
        if (CheckRequest(substanceIds, copiesPerSubstance) is var invalid and not SubstanceOutcome.Succeeded)
        {
            return Failure(invalid);
        }

        await using var query = sessions.QuerySession();
        var substances = (await query.LoadManyAsync<SubstanceDocument>(cancellationToken, [.. substanceIds.Distinct()]))
            .ToDictionary(substance => substance.Id);
        if (Unprintable(substanceIds, substances) is { } refused)
        {
            return refused;
        }

        return await CardsAsync(
            query,
            [
                .. substanceIds.SelectMany(substanceId =>
                    Enumerable.Repeat((substanceId, ISubstancePrintService.SampleQrCode), copiesPerSubstance))
            ],
            cancellationToken);
    }

    private static SubstanceOutcome CheckRequest(IReadOnlyList<Guid> substanceIds, int copiesPerSubstance) =>
        substanceIds.Count == 0 ? SubstanceOutcome.NoSubstancesSelected
        : copiesPerSubstance is < 1 or > ISubstancePrintService.MaxCopiesPerSubstance ? SubstanceOutcome.InvalidCopyCount
        : (long)substanceIds.Count * copiesPerSubstance > ISubstancePrintService.MaxCards ? SubstanceOutcome.TooManyCards
        : SubstanceOutcome.Succeeded;

    private static SubstanceResult<SubstanceCardSet>? Unprintable(IReadOnlyList<Guid> substanceIds,
        IReadOnlyDictionary<Guid, SubstanceDocument> substances)
    {
        Guid[] unknown = [.. substanceIds.Distinct().Where(id => !substances.ContainsKey(id))];
        return unknown.Length > 0 ? SubstanceResult<SubstanceCardSet>.Unknown(SubstanceOutcome.UnknownSubstances, unknown)
            : IsMixed(substances.Values) ? Failure(SubstanceOutcome.MixedCardKinds)
            : substances.Values.Any(substance => substance.IsArchived) ? Failure(SubstanceOutcome.SubstanceArchived)
            : null;
    }

    private static bool IsMixed(IEnumerable<SubstanceDocument> substances) =>
        substances.Select(substance => SubstanceCardKinds.For(substance.Role)).Distinct().Skip(1).Any();

    private static async Task<(SubstanceResult<SubstanceCardSet>? Refused, IReadOnlyDictionary<Guid, SubstanceDocument> Substances)>
        LockPrintableSubstancesAsync(IDocumentSession session, IReadOnlyList<Guid> substanceIds, CancellationToken cancellationToken)
    {
        var streams = await session.Events.FetchManyForWriting<SubstanceDocument>([.. substanceIds.Distinct()], cancellationToken);
        var substances = new Dictionary<Guid, SubstanceDocument>();
        foreach (var stream in streams)
        {
            stream.AlwaysEnforceConsistency = true;
            if (stream.Aggregate is { } substance)
            {
                substances[substance.Id] = substance;
            }
        }

        return (Unprintable(substanceIds, substances), substances);
    }

    /// <summary>
    /// A repeated print request with the same substances and count answers with the copies already made; any other
    /// content under the same identifier is refused.
    /// </summary>
    private static async Task<SubstanceResult<SubstanceCardSet>> RepeatedAsync(IQuerySession session, SubstancePrintDocument print,
        IReadOnlyList<Guid> substanceIds, int copiesPerSubstance, CancellationToken cancellationToken)
    {
        if (!print.SubstanceIds.SequenceEqual(substanceIds) || print.CopiesPerSubstance != copiesPerSubstance)
        {
            return Failure(SubstanceOutcome.PrintIdInUse);
        }

        var copies = (await session.LoadManyAsync<SubstanceCopyDocument>(cancellationToken, print.CopyIds))
            .ToDictionary(copy => copy.Id);
        return await CardsAsync(session, [.. print.CopyIds.Select(id => (copies[id].SubstanceId, ItemCopyCodes.Format(id)))],
            cancellationToken);
    }

    private async Task<SubstanceResult<SubstanceCardSet>> AfterLostPrintAsync(Guid printId, IReadOnlyList<Guid> substanceIds,
        int copiesPerSubstance, SubstanceOutcome otherwise, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<SubstancePrintDocument>(printId, cancellationToken) is { } committed
            ? await RepeatedAsync(query, committed, substanceIds, copiesPerSubstance, cancellationToken)
            : Failure(otherwise);
    }

    /// <summary>
    /// Builds the cards of <paramref name="cards"/> from the substances' current details, in order. Archived substances
    /// are allowed, because only reprints and repeated prints come here with existing copies.
    /// </summary>
    private static async Task<SubstanceResult<SubstanceCardSet>> CardsAsync(IQuerySession session,
        IReadOnlyList<(Guid SubstanceId, string QrCode)> cards, CancellationToken cancellationToken)
    {
        var substances = (await session.LoadManyAsync<SubstanceDocument>(cancellationToken,
                [.. cards.Select(card => card.SubstanceId).Distinct()]))
            .ToDictionary(substance => substance.Id);
        if (IsMixed(substances.Values))
        {
            return Failure(SubstanceOutcome.MixedCardKinds);
        }

        var types = await TypeNamesAsync(session, substances.Values, cancellationToken);
        return Success([.. cards.Select(card => ToCard(substances[card.SubstanceId], types, card.QrCode))], substances.Values);
    }

    private static async Task<IReadOnlyDictionary<Guid, string>> TypeNamesAsync(IQuerySession session,
        IEnumerable<SubstanceDocument> substances, CancellationToken cancellationToken)
    {
        Guid[] typeIds = [.. substances.Select(substance => substance.SubstanceTypeId).Distinct()];
        return typeIds.Length == 0
            ? new Dictionary<Guid, string>()
            : (await session.LoadManyAsync<SubstanceTypeDocument>(cancellationToken, typeIds))
                .ToDictionary(type => type.Id, type => type.Name);
    }

    private static SubstanceCard ToCard(SubstanceDocument substance, IReadOnlyDictionary<Guid, string> types, string qrCode) =>
        new(
            types.GetValueOrDefault(substance.SubstanceTypeId, string.Empty),
            substance.Name,
            qrCode,
            substance.UseMode,
            substance.Description,
            substance.Effect,
            substance.Efficacy,
            substance.ExpiresOn,
            substance.IsArchived);

    private static SubstanceResult<SubstanceCardSet> Success(IReadOnlyList<SubstanceCard> cards,
        IEnumerable<SubstanceDocument> substances) =>
        SubstanceResult<SubstanceCardSet>.Success(new SubstanceCardSet(
            SubstanceCardKinds.For(substances.First().Role), cards));

    private static SubstanceResult<SubstanceCardSet> Failure(SubstanceOutcome outcome) =>
        SubstanceResult<SubstanceCardSet>.Failure(outcome);
}
