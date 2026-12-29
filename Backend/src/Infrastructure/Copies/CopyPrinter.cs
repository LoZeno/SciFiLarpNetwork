using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.Copies;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;
using SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>
/// Prints copies for every catalog whose subjects print as copies; <paramref name="rules"/> says what the catalog allows.
/// A print is its own stream, started with the identifier the client chose, so a repeated print request collides with
/// the print already made, whatever its kind. Each copy is a new stream. The printed subjects are read but never
/// appended to, so printing never changes a subject; their streams are locked so a subject archived meanwhile rejects
/// the print. A catalog only sees its own copies and prints: another kind's are unknown to it.
/// </summary>
/// <typeparam name="TSubject">The catalog's subject document, which is also its stream aggregate.</typeparam>
/// <typeparam name="TRefusal">The catalog's own reasons to refuse subjects.</typeparam>
internal sealed class CopyPrinter<TSubject, TRefusal>(
    AttributedSessionFactory sessions,
    TimeProvider timeProvider,
    PrintRules<TSubject, TRefusal> rules)
    where TSubject : class
    where TRefusal : struct
{
    private const int ProductAttempts = 5;

    public Task<PrintOutcome<TSubject, TRefusal>> PrintAsync(Guid printId, IReadOnlyList<Guid> subjectIds,
        int copiesPerSubject, CancellationToken cancellationToken) =>
        PrintAsync(new PrintRequest(printId, [.. subjectIds.Select(id => new PrintLine(id, copiesPerSubject))], copiesPerSubject, null),
            cancellationToken);

    /// <summary>Prints each subject with its own number of copies, for the print list of <paramref name="larpEventId"/>.</summary>
    public Task<PrintOutcome<TSubject, TRefusal>> PrintLinesAsync(Guid printId, IReadOnlyList<PrintLine> lines, Guid larpEventId,
        CancellationToken cancellationToken) =>
        PrintAsync(new PrintRequest(printId, lines, null, larpEventId), cancellationToken);

    private async Task<PrintOutcome<TSubject, TRefusal>> PrintAsync(PrintRequest request, CancellationToken cancellationToken)
    {
        if (request.PrintId == Guid.Empty)
        {
            return PrintOutcome<TSubject, TRefusal>.Failed(CopyOutcome.InvalidPrintId);
        }

        if (CheckRequest(request.Lines) is { } invalid)
        {
            return PrintOutcome<TSubject, TRefusal>.Failed(invalid);
        }

        await using var session = sessions.OpenSession();
        if (await session.LoadAsync<PrintDocument>(request.PrintId, cancellationToken) is { } existing)
        {
            return await RepeatedAsync(session, existing, request, cancellationToken);
        }

        Guid[] subjectIds = [.. request.Lines.Select(line => line.SubjectId)];
        var subjects = await LockSubjectsAsync(session, subjectIds, cancellationToken);
        if (Unprintable(subjectIds, subjects) is { } refused)
        {
            return refused;
        }

        var now = timeProvider.GetUtcNow();
        var copies = request.Lines
            .SelectMany(line => Enumerable.Range(0, line.Copies).Select(_ => (line.SubjectId, CopyId: Guid.NewGuid())))
            .ToArray();
        session.Events.StartStream<PrintDocument>(request.PrintId, new PrintCreated(
            request.PrintId,
            rules.Kind,
            subjectIds,
            request.UniformCopies ?? 0,
            [.. copies.Select(copy => copy.CopyId)],
            now,
            request.UniformCopies is null ? [.. request.Lines.Select(line => line.Copies)] : null,
            request.LarpEventId));
        foreach (var (subjectId, copyId) in copies)
        {
            session.Events.StartStream<CopyDocument>(copyId, new CopyPrinted(copyId, rules.Kind, subjectId, request.PrintId, now));
        }

        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return await AfterLostPrintAsync(request, CopyOutcome.ConcurrentChange, cancellationToken);
            }
        }
        catch (ExistingStreamIdCollisionException)
        {
            return await AfterLostPrintAsync(request, CopyOutcome.PrintIdInUse, cancellationToken);
        }

        return PrintOutcome<TSubject, TRefusal>.Printed(
            [.. copies.Select(copy => new PrintedCard<TSubject>(subjects[copy.SubjectId], CopyCodes.Format(copy.CopyId)))]);
    }

    /// <summary>
    /// Prints one card for each workbench product and marks the products as printed, all or nothing. A product whose
    /// subject was archived still prints, because the player already paid for it (WEBFORM-23).
    /// </summary>
    /// <param name="createSubjects">Creates the subjects of the cards with the print; <see langword="null"/> when the cards
    /// are those of what was made.</param>
    public async Task<PrintOutcome<TSubject, TRefusal>> PrintProductsAsync(Guid printId, IReadOnlyList<Guid> productIds,
        ProductSubjectCreation<TSubject>? createSubjects, CancellationToken cancellationToken)
    {
        if (printId == Guid.Empty)
        {
            return PrintOutcome<TSubject, TRefusal>.Failed(CopyOutcome.InvalidPrintId);
        }

        Guid[] products = [.. productIds.Distinct()];
        if (products.Length == 0 || products.Length > rules.MaxCards)
        {
            return PrintOutcome<TSubject, TRefusal>.Failed(
                products.Length == 0 ? CopyOutcome.NoSubjectsSelected : CopyOutcome.TooManyCards);
        }

        for (var attempt = 0; attempt < ProductAttempts; attempt++)
        {
            if (await TryPrintProductsAsync(printId, products, createSubjects ?? LoadMadeSubjectsAsync, cancellationToken) is { } outcome)
            {
                return outcome;
            }
        }

        return PrintOutcome<TSubject, TRefusal>.Failed(CopyOutcome.ConcurrentChange);
    }

    /// <returns><see langword="null"/> when another change was saved first and nothing was written.</returns>
    private async Task<PrintOutcome<TSubject, TRefusal>?> TryPrintProductsAsync(Guid printId, Guid[] productIds,
        ProductSubjectCreation<TSubject> subjectsOf, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession();
        if (await FindRepeatedProductsAsync(session, printId, productIds, cancellationToken) is { } repeated)
        {
            return repeated;
        }

        var streams = await session.Events.FetchManyForWriting<WorkbenchProductDocument>(productIds, cancellationToken);
        Guid[] unknown = [.. productIds.Where((_, index) => streams[index].Aggregate?.CardKind != rules.Kind)];
        if (unknown.Length > 0)
        {
            return PrintOutcome<TSubject, TRefusal>.Unknown(CopyOutcome.UnknownProducts, unknown);
        }

        WorkbenchProductDocument[] products = [.. streams.Select(stream => stream.Aggregate!)];
        if (products.FirstOrDefault(product => product.State != WorkbenchProductState.Waiting) is { } closed)
        {
            // Another copy of this request may have printed the products after its identifier was looked up.
            return await FindRepeatedProductsAsync(session, printId, productIds, cancellationToken)
                ?? PrintOutcome<TSubject, TRefusal>.Failed(closed.State == WorkbenchProductState.Cancelled
                    ? CopyOutcome.ProductCancelled
                    : CopyOutcome.ProductAlreadyPrinted);
        }

        var now = timeProvider.GetUtcNow();
        var subjects = await subjectsOf(session, products, now, cancellationToken);
        if (rules.RefuseExisting([.. subjects]) is { } refusal)
        {
            return PrintOutcome<TSubject, TRefusal>.Refused(refusal);
        }

        Guid[] subjectIds = [.. subjects.Select(rules.SubjectId)];
        Guid[] copyIds = [.. products.Select(_ => Guid.NewGuid())];
        session.Events.StartStream<PrintDocument>(printId, new PrintCreated(
            printId, rules.Kind, subjectIds, CopiesPerSubject: 1, copyIds, now, ProductIds: productIds));
        for (var index = 0; index < products.Length; index++)
        {
            session.Events.StartStream<CopyDocument>(copyIds[index],
                new CopyPrinted(copyIds[index], rules.Kind, subjectIds[index], printId, now));
            streams[index].AppendOne(new WorkbenchProductPrinted(productIds[index], printId, copyIds[index],
                rules.Kind == CopySubjectKind.Datapad ? subjectIds[index] : null, now));
        }

        return await session.TrySaveFirstAsync(cancellationToken)
            ? PrintOutcome<TSubject, TRefusal>.Printed(
                [.. subjects.Select((subject, index) => new PrintedCard<TSubject>(subject, CopyCodes.Format(copyIds[index])))])
            : null;
    }

    /// <summary>What was made, for the products whose cards show it.</summary>
    private async Task<IReadOnlyList<TSubject>> LoadMadeSubjectsAsync(IDocumentSession session,
        IReadOnlyList<WorkbenchProductDocument> products, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var subjects = (await session.LoadManyAsync<TSubject>(
                cancellationToken, [.. products.Select(product => product.SubjectId).Distinct()]))
            .ToDictionary(rules.SubjectId);
        return [.. products.Select(product => subjects[product.SubjectId])];
    }

    /// <returns>The answer to a print identifier used before, or <see langword="null"/> when it is new.</returns>
    private async Task<PrintOutcome<TSubject, TRefusal>?> FindRepeatedProductsAsync(IQuerySession session, Guid printId,
        Guid[] productIds, CancellationToken cancellationToken)
    {
        if (await session.LoadAsync<PrintDocument>(printId, cancellationToken) is not { } existing)
        {
            return null;
        }

        return existing.Kind == rules.Kind && existing.ProductIds is { } printed && printed.SequenceEqual(productIds)
            ? await PrintedCardsAsync(session, existing, cancellationToken)
            : PrintOutcome<TSubject, TRefusal>.Failed(CopyOutcome.PrintIdInUse);
    }

    public async Task<PrintOutcome<TSubject, TRefusal>> ReprintAsync(IReadOnlyList<Guid> copyIds, CancellationToken cancellationToken)
    {
        if (copyIds.Count == 0)
        {
            return PrintOutcome<TSubject, TRefusal>.Failed(CopyOutcome.NoCopiesSelected);
        }

        if (copyIds.Count > rules.MaxCards)
        {
            return PrintOutcome<TSubject, TRefusal>.Failed(CopyOutcome.TooManyCards);
        }

        await using var query = sessions.QuerySession();
        var copies = (await query.LoadManyAsync<CopyDocument>(cancellationToken, [.. copyIds.Distinct()]))
            .Where(copy => copy.Kind == rules.Kind)
            .ToDictionary(copy => copy.Id);
        Guid[] unknown = [.. copyIds.Distinct().Where(id => !copies.ContainsKey(id))];
        if (unknown.Length > 0)
        {
            return PrintOutcome<TSubject, TRefusal>.Unknown(CopyOutcome.UnknownCopies, unknown);
        }

        return await ExistingCardsAsync(query, [.. copyIds.Select(id => (copies[id].SubjectId, CopyCodes.Format(id)))],
            cancellationToken);
    }

    public async Task<PrintOutcome<TSubject, TRefusal>> ReprintPrintAsync(Guid printId, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<PrintDocument>(printId, cancellationToken) is { } print && print.Kind == rules.Kind
            ? await ReprintAsync(print.CopyIds, cancellationToken)
            : PrintOutcome<TSubject, TRefusal>.Failed(CopyOutcome.NotFound);
    }

    public Task<PrintOutcome<TSubject, TRefusal>> PreviewAsync(IReadOnlyList<Guid> subjectIds, int copiesPerSubject,
        CancellationToken cancellationToken) =>
        PreviewLinesAsync([.. subjectIds.Select(id => new PrintLine(id, copiesPerSubject))], cancellationToken);

    public async Task<PrintOutcome<TSubject, TRefusal>> PreviewLinesAsync(IReadOnlyList<PrintLine> lines,
        CancellationToken cancellationToken)
    {
        if (CheckRequest(lines) is { } invalid)
        {
            return PrintOutcome<TSubject, TRefusal>.Failed(invalid);
        }

        Guid[] subjectIds = [.. lines.Select(line => line.SubjectId)];
        await using var query = sessions.QuerySession();
        var subjects = (await query.LoadManyAsync<TSubject>(cancellationToken, [.. subjectIds.Distinct()])).ToDictionary(rules.SubjectId);
        return Unprintable(subjectIds, subjects) ?? PrintOutcome<TSubject, TRefusal>.Printed(
        [
            .. lines.SelectMany(line =>
                Enumerable.Repeat(new PrintedCard<TSubject>(subjects[line.SubjectId], rules.SampleQrCode), line.Copies))
        ]);
    }

    private CopyOutcome? CheckRequest(IReadOnlyList<PrintLine> lines) =>
        lines.Count == 0 ? CopyOutcome.NoSubjectsSelected
        : lines.Any(line => line.Copies < 1 || line.Copies > rules.MaxCopiesPerSubject) ? CopyOutcome.InvalidCopyCount
        : lines.Sum(line => (long)line.Copies) > rules.MaxCards ? CopyOutcome.TooManyCards
        : null;

    private PrintOutcome<TSubject, TRefusal>? Unprintable(IReadOnlyList<Guid> subjectIds, IReadOnlyDictionary<Guid, TSubject> subjects)
    {
        Guid[] unknown = [.. subjectIds.Distinct().Where(id => !subjects.ContainsKey(id))];
        return unknown.Length > 0 ? PrintOutcome<TSubject, TRefusal>.Unknown(CopyOutcome.UnknownSubjects, unknown)
            : rules.RefuseNew([.. subjects.Values]) is { } refusal ? PrintOutcome<TSubject, TRefusal>.Refused(refusal)
            : null;
    }

    private async Task<Dictionary<Guid, TSubject>> LockSubjectsAsync(IDocumentSession session, IReadOnlyList<Guid> subjectIds,
        CancellationToken cancellationToken)
    {
        var streams = await session.Events.FetchManyForWriting<TSubject>([.. subjectIds.Distinct()], cancellationToken);
        var subjects = new Dictionary<Guid, TSubject>();
        foreach (var stream in streams)
        {
            stream.AlwaysEnforceConsistency = true;
            if (stream.Aggregate is { } subject)
            {
                subjects[rules.SubjectId(subject)] = subject;
            }
        }

        return subjects;
    }

    /// <summary>
    /// A repeated print request with the same subjects, counts and event answers with the copies already made; any
    /// other content under the same identifier, including another kind's print, is refused.
    /// </summary>
    private async Task<PrintOutcome<TSubject, TRefusal>> RepeatedAsync(IQuerySession session, PrintDocument print,
        PrintRequest request, CancellationToken cancellationToken)
    {
        if (print.Kind != rules.Kind || !print.Lines.SequenceEqual(request.Lines) || print.LarpEventId != request.LarpEventId
            || print.ProductIds is not null)
        {
            return PrintOutcome<TSubject, TRefusal>.Failed(CopyOutcome.PrintIdInUse);
        }

        return await PrintedCardsAsync(session, print, cancellationToken);
    }

    private async Task<PrintOutcome<TSubject, TRefusal>> PrintedCardsAsync(IQuerySession session, PrintDocument print,
        CancellationToken cancellationToken)
    {
        var copies = (await session.LoadManyAsync<CopyDocument>(cancellationToken, print.CopyIds)).ToDictionary(copy => copy.Id);
        return await ExistingCardsAsync(session, [.. print.CopyIds.Select(id => (copies[id].SubjectId, CopyCodes.Format(id)))],
            cancellationToken);
    }

    private async Task<PrintOutcome<TSubject, TRefusal>> AfterLostPrintAsync(PrintRequest request, CopyOutcome otherwise,
        CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<PrintDocument>(request.PrintId, cancellationToken) is { } committed
            ? await RepeatedAsync(query, committed, request, cancellationToken)
            : PrintOutcome<TSubject, TRefusal>.Failed(otherwise);
    }

    /// <summary>The cards of existing copies, from their subjects' current details. Archived subjects are allowed.</summary>
    private async Task<PrintOutcome<TSubject, TRefusal>> ExistingCardsAsync(IQuerySession session,
        IReadOnlyList<(Guid SubjectId, string QrCode)> cards, CancellationToken cancellationToken)
    {
        var subjects = (await session.LoadManyAsync<TSubject>(cancellationToken, [.. cards.Select(card => card.SubjectId).Distinct()]))
            .ToDictionary(rules.SubjectId);
        return rules.RefuseExisting([.. subjects.Values]) is { } refusal
            ? PrintOutcome<TSubject, TRefusal>.Refused(refusal)
            : PrintOutcome<TSubject, TRefusal>.Printed(
                [.. cards.Select(card => new PrintedCard<TSubject>(subjects[card.SubjectId], card.QrCode))]);
    }

    /// <param name="UniformCopies">The copies of every subject for a catalog print; <see langword="null"/> when each line
    /// has its own count.</param>
    private sealed record PrintRequest(Guid PrintId, IReadOnlyList<PrintLine> Lines, int? UniformCopies, Guid? LarpEventId);
}
