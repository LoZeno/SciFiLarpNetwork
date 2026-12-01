using Marten;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using ExistingStreamIdCollisionException = Marten.Exceptions.ExistingStreamIdCollisionException;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>
/// Printing shared by every catalog whose subjects print as copies. A print is its own stream, started with the
/// identifier the client chose, so a repeated print request collides with the print already made, whatever its kind.
/// Each copy is a new stream. The printed subjects are read but never appended to, so printing never changes a subject;
/// their streams are locked so a subject archived meanwhile rejects the print. A catalog only sees its own copies and
/// prints: another kind's are unknown to it.
/// </summary>
/// <typeparam name="TSubject">The catalog's subject document, which is also its stream aggregate.</typeparam>
/// <typeparam name="TResult">The catalog's result of a print, reprint or preview.</typeparam>
internal abstract class PrintServiceBase<TSubject, TResult>(AttributedSessionFactory sessions, TimeProvider timeProvider)
    where TSubject : class
    where TResult : class
{
    protected abstract CopySubjectKind Kind { get; }

    protected abstract int MaxCards { get; }

    protected abstract int MaxCopiesPerSubject { get; }

    protected abstract string SampleQrCode { get; }

    public async Task<TResult> PrintAsync(Guid printId, IReadOnlyList<Guid> subjectIds, int copiesPerSubject,
        CancellationToken cancellationToken = default)
    {
        if (printId == Guid.Empty)
        {
            return Failure(CopyOutcome.InvalidPrintId);
        }

        if (CheckRequest(subjectIds, copiesPerSubject) is { } invalid)
        {
            return Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        if (await session.LoadAsync<PrintDocument>(printId, cancellationToken) is { } existing)
        {
            return await RepeatedAsync(session, existing, subjectIds, copiesPerSubject, cancellationToken);
        }

        var (refused, subjects) = await LockPrintableSubjectsAsync(session, subjectIds, cancellationToken);
        if (refused is not null)
        {
            return refused;
        }

        var now = timeProvider.GetUtcNow();
        var copies = subjectIds
            .SelectMany(subjectId => Enumerable.Range(0, copiesPerSubject).Select(_ => (SubjectId: subjectId, CopyId: Guid.NewGuid())))
            .ToArray();
        session.Events.StartStream<PrintDocument>(printId,
            new PrintCreated(printId, Kind, [.. subjectIds], copiesPerSubject, [.. copies.Select(copy => copy.CopyId)], now));
        foreach (var (subjectId, copyId) in copies)
        {
            session.Events.StartStream<CopyDocument>(copyId, new CopyPrinted(copyId, Kind, subjectId, printId, now));
        }

        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return await AfterLostPrintAsync(printId, subjectIds, copiesPerSubject, CopyOutcome.ConcurrentChange,
                    cancellationToken);
            }
        }
        catch (ExistingStreamIdCollisionException)
        {
            return await AfterLostPrintAsync(printId, subjectIds, copiesPerSubject, CopyOutcome.PrintIdInUse, cancellationToken);
        }

        return await CardsAsync(session, subjects,
            [.. copies.Select(copy => (copy.SubjectId, CopyCodes.Format(copy.CopyId)))], CancellationToken.None);
    }

    public async Task<TResult> ReprintAsync(IReadOnlyList<Guid> copyIds, CancellationToken cancellationToken = default)
    {
        if (copyIds.Count == 0)
        {
            return Failure(CopyOutcome.NoCopiesSelected);
        }

        if (copyIds.Count > MaxCards)
        {
            return Failure(CopyOutcome.TooManyCards);
        }

        await using var query = sessions.QuerySession();
        var copies = (await query.LoadManyAsync<CopyDocument>(cancellationToken, [.. copyIds.Distinct()]))
            .Where(copy => copy.Kind == Kind)
            .ToDictionary(copy => copy.Id);
        Guid[] unknown = [.. copyIds.Distinct().Where(id => !copies.ContainsKey(id))];
        if (unknown.Length > 0)
        {
            return Unknown(CopyOutcome.UnknownCopies, unknown);
        }

        return await CardsOfExistingSubjectsAsync(query, [.. copyIds.Select(id => (copies[id].SubjectId, CopyCodes.Format(id)))],
            cancellationToken);
    }

    public async Task<TResult> ReprintPrintAsync(Guid printId, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<PrintDocument>(printId, cancellationToken) is { } print && print.Kind == Kind
            ? await ReprintAsync(print.CopyIds, cancellationToken)
            : Failure(CopyOutcome.NotFound);
    }

    public async Task<TResult> PreviewAsync(IReadOnlyList<Guid> subjectIds, int copiesPerSubject,
        CancellationToken cancellationToken = default)
    {
        if (CheckRequest(subjectIds, copiesPerSubject) is { } invalid)
        {
            return Failure(invalid);
        }

        await using var query = sessions.QuerySession();
        var subjects = (await query.LoadManyAsync<TSubject>(cancellationToken, [.. subjectIds.Distinct()]))
            .ToDictionary(IdOf);
        if (Unprintable(subjectIds, subjects) is { } refused)
        {
            return refused;
        }

        return await CardsAsync(
            query,
            subjects,
            [.. subjectIds.SelectMany(subjectId => Enumerable.Repeat((subjectId, SampleQrCode), copiesPerSubject))],
            cancellationToken);
    }

    protected abstract Guid IdOf(TSubject subject);

    /// <summary>The catalog's refusal of subjects that all exist, such as an archived one; <see langword="null"/> when they print.</summary>
    protected abstract TResult? Refuse(IReadOnlyCollection<TSubject> subjects);

    /// <summary>
    /// Builds the cards of <paramref name="cards"/> from the subjects' current details, in order. Archived subjects come
    /// here only with existing copies (reprints and repeated prints), so they are allowed.
    /// </summary>
    protected abstract Task<TResult> CardsAsync(IQuerySession session, IReadOnlyDictionary<Guid, TSubject> subjects,
        IReadOnlyList<(Guid SubjectId, string QrCode)> cards, CancellationToken cancellationToken);

    protected abstract TResult Failure(CopyOutcome outcome);

    protected abstract TResult Unknown(CopyOutcome outcome, IReadOnlyList<Guid> unknownIds);

    private CopyOutcome? CheckRequest(IReadOnlyList<Guid> subjectIds, int copiesPerSubject) =>
        subjectIds.Count == 0 ? CopyOutcome.NoSubjectsSelected
        : copiesPerSubject < 1 || copiesPerSubject > MaxCopiesPerSubject ? CopyOutcome.InvalidCopyCount
        : (long)subjectIds.Count * copiesPerSubject > MaxCards ? CopyOutcome.TooManyCards
        : null;

    private TResult? Unprintable(IReadOnlyList<Guid> subjectIds, IReadOnlyDictionary<Guid, TSubject> subjects)
    {
        Guid[] unknown = [.. subjectIds.Distinct().Where(id => !subjects.ContainsKey(id))];
        return unknown.Length > 0 ? Unknown(CopyOutcome.UnknownSubjects, unknown) : Refuse([.. subjects.Values]);
    }

    private async Task<(TResult? Refused, IReadOnlyDictionary<Guid, TSubject> Subjects)> LockPrintableSubjectsAsync(
        IDocumentSession session, IReadOnlyList<Guid> subjectIds, CancellationToken cancellationToken)
    {
        var streams = await session.Events.FetchManyForWriting<TSubject>([.. subjectIds.Distinct()], cancellationToken);
        var subjects = new Dictionary<Guid, TSubject>();
        foreach (var stream in streams)
        {
            stream.AlwaysEnforceConsistency = true;
            if (stream.Aggregate is { } subject)
            {
                subjects[IdOf(subject)] = subject;
            }
        }

        return (Unprintable(subjectIds, subjects), subjects);
    }

    /// <summary>
    /// A repeated print request with the same subjects and count answers with the copies already made; any other
    /// content under the same identifier, including another kind's print, is refused.
    /// </summary>
    private async Task<TResult> RepeatedAsync(IQuerySession session, PrintDocument print, IReadOnlyList<Guid> subjectIds,
        int copiesPerSubject, CancellationToken cancellationToken)
    {
        if (!print.SubjectIds.SequenceEqual(subjectIds) || print.CopiesPerSubject != copiesPerSubject)
        {
            return Failure(CopyOutcome.PrintIdInUse);
        }

        var copies = (await session.LoadManyAsync<CopyDocument>(cancellationToken, print.CopyIds)).ToDictionary(copy => copy.Id);
        return await CardsOfExistingSubjectsAsync(session,
            [.. print.CopyIds.Select(id => (copies[id].SubjectId, CopyCodes.Format(id)))], cancellationToken);
    }

    private async Task<TResult> AfterLostPrintAsync(Guid printId, IReadOnlyList<Guid> subjectIds, int copiesPerSubject,
        CopyOutcome otherwise, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<PrintDocument>(printId, cancellationToken) is { } committed
            ? await RepeatedAsync(query, committed, subjectIds, copiesPerSubject, cancellationToken)
            : Failure(otherwise);
    }

    private async Task<TResult> CardsOfExistingSubjectsAsync(IQuerySession session,
        IReadOnlyList<(Guid SubjectId, string QrCode)> cards, CancellationToken cancellationToken)
    {
        var subjects = (await session.LoadManyAsync<TSubject>(cancellationToken, [.. cards.Select(card => card.SubjectId).Distinct()]))
            .ToDictionary(IdOf);
        return await CardsAsync(session, subjects, cards, cancellationToken);
    }
}
