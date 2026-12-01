using Marten;
using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Events.CopyEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <summary>
/// Copy reads and changes shared by every catalog whose subjects print as copies. Each copy is its own stream, so
/// deactivating one copy never conflicts with changes to its subject or to other copies, and two commands changing the
/// same copy at once conflict on that copy's version. A catalog only sees its own copies: another kind's are not found.
/// </summary>
/// <typeparam name="TSubject">The catalog's subject document.</typeparam>
/// <typeparam name="TSummary">The catalog's summary of one copy.</typeparam>
/// <typeparam name="TResult">The catalog's result of a copy change.</typeparam>
internal abstract class CopyServiceBase<TSubject, TSummary, TResult>(AttributedSessionFactory sessions, TimeProvider timeProvider)
    where TSubject : class
    where TSummary : class
    where TResult : class
{
    protected abstract CopySubjectKind Kind { get; }

    public async Task<IReadOnlyList<TSummary>?> GetCopiesAsync(Guid subjectId, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        if (await query.LoadAsync<TSubject>(subjectId, cancellationToken) is null)
        {
            return null;
        }

        var copies = await query.Query<CopyDocument>()
            .Where(copy => copy.SubjectId == subjectId)
            .ToListAsync(cancellationToken);
        var administrators = await AdministratorNames.LoadAsync(
            query, copies.SelectMany(copy => new[] { copy.PrintedBy, copy.ChangedBy }), cancellationToken);
        return
        [
            .. copies
                .OrderByDescending(copy => copy.PrintedAtUtc)
                .ThenBy(copy => copy.PrintId)
                .ThenBy(copy => copy.Id)
                .Select(copy => ToSummary(copy, administrators))
        ];
    }

    public async Task<TSummary?> GetCopyAsync(Guid copyId, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<CopyDocument>(copyId, cancellationToken) is { } copy && copy.Kind == Kind
            ? await SummarizeAsync(query, copy, cancellationToken)
            : null;
    }

    public Task<TResult> DeactivateCopyAsync(Guid copyId, CancellationToken cancellationToken = default) =>
        SetActiveAsync(copyId, active: false, cancellationToken);

    public Task<TResult> ReactivateCopyAsync(Guid copyId, CancellationToken cancellationToken = default) =>
        SetActiveAsync(copyId, active: true, cancellationToken);

    protected abstract TSummary ToSummary(CopyDocument copy, AdministratorNames administrators);

    protected abstract TResult Success(TSummary summary);

    protected abstract TResult Failure(CopyOutcome outcome);

    private async Task<TResult> SetActiveAsync(Guid copyId, bool active, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<CopyDocument>(copyId, cancellationToken);
        if (stream.Aggregate is not { } current || current.Kind != Kind)
        {
            return Failure(CopyOutcome.NotFound);
        }

        if (current.IsActive != active)
        {
            var now = timeProvider.GetUtcNow();
            stream.AppendOne(active
                ? new CopyReactivated(copyId, Kind, current.SubjectId, now)
                : new CopyDeactivated(copyId, Kind, current.SubjectId, now));
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return Failure(CopyOutcome.ConcurrentChange);
            }
        }

        var saved = await session.LoadAsync<CopyDocument>(copyId, CancellationToken.None);
        return Success(await SummarizeAsync(session, saved!, CancellationToken.None));
    }

    private async Task<TSummary> SummarizeAsync(IQuerySession session, CopyDocument copy, CancellationToken cancellationToken) =>
        ToSummary(copy, await AdministratorNames.LoadAsync(session, [copy.PrintedBy, copy.ChangedBy], cancellationToken));
}
