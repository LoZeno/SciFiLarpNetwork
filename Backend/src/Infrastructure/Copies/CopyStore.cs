using Marten;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>
/// Reads and changes the copies of one catalog's subjects. Each copy is its own stream, so deactivating one copy never
/// conflicts with changes to its subject or to other copies, and two commands changing the same copy at once conflict
/// on that copy's version. Another kind's copies are not found.
/// </summary>
/// <typeparam name="TSubject">The catalog's subject document.</typeparam>
/// <typeparam name="TSummary">The catalog's summary of one copy, made by <paramref name="summarize"/>.</typeparam>
internal sealed class CopyStore<TSubject, TSummary>(
    AttributedSessionFactory sessions,
    TimeProvider timeProvider,
    CopySubjectKind kind,
    Func<CopyDocument, AdministratorNames, TSummary> summarize)
    where TSubject : class
    where TSummary : class
{
    /// <summary>The subject's copies, newest print first; <see langword="null"/> when the subject does not exist.</summary>
    public async Task<IReadOnlyList<TSummary>?> GetCopiesAsync(Guid subjectId, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        if (await query.LoadAsync<TSubject>(subjectId, cancellationToken) is null)
        {
            return null;
        }

        var copies = await query.Query<CopyDocument>()
            .Where(copy => copy.Kind == kind && copy.SubjectId == subjectId)
            .ToListAsync(cancellationToken);
        var administrators = await AdministratorNames.LoadAsync(
            query, copies.SelectMany(copy => new[] { copy.PrintedBy, copy.ChangedBy }), cancellationToken);
        return
        [
            .. copies
                .OrderByDescending(copy => copy.PrintedAtUtc)
                .ThenBy(copy => copy.PrintId)
                .ThenBy(copy => copy.Id)
                .Select(copy => summarize(copy, administrators))
        ];
    }

    public async Task<TSummary?> GetCopyAsync(Guid copyId, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<CopyDocument>(copyId, cancellationToken) is { } copy && copy.Kind == kind
            ? await SummarizeAsync(query, copy, cancellationToken)
            : null;
    }

    public async Task<CopyChange<TSummary>> SetActiveAsync(Guid copyId, bool active, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<CopyDocument>(copyId, cancellationToken);
        if (stream.Aggregate is not { } current || current.Kind != kind)
        {
            return new CopyChange<TSummary>(null, CopyOutcome.NotFound);
        }

        if (current.IsActive != active)
        {
            var now = timeProvider.GetUtcNow();
            stream.AppendOne(active
                ? new CopyReactivated(copyId, kind, current.SubjectId, now)
                : new CopyDeactivated(copyId, kind, current.SubjectId, now));
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return new CopyChange<TSummary>(null, CopyOutcome.ConcurrentChange);
            }
        }

        var saved = await session.LoadAsync<CopyDocument>(copyId, CancellationToken.None);
        return new CopyChange<TSummary>(await SummarizeAsync(session, saved!, CancellationToken.None), null);
    }

    private async Task<TSummary> SummarizeAsync(IQuerySession session, CopyDocument copy, CancellationToken cancellationToken) =>
        summarize(copy, await AdministratorNames.LoadAsync(session, [copy.PrintedBy, copy.ChangedBy], cancellationToken));
}
