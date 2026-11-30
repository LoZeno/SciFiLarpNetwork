using Marten;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Events.SubstanceCopyEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Administration;
using SciFiLarpNetwork.Backend.Infrastructure.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances;

/// <summary>
/// Each copy is its own stream, so deactivating one copy never conflicts with changes to its substance or to other
/// copies, and two commands changing the same copy at once conflict on that copy's version.
/// </summary>
internal sealed class SubstanceCopyService(AttributedSessionFactory sessions, TimeProvider timeProvider) : ISubstanceCopyService
{
    public async Task<IReadOnlyList<SubstanceCopySummary>?> GetCopiesAsync(Guid substanceId,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        if (await query.LoadAsync<SubstanceDocument>(substanceId, cancellationToken) is null)
        {
            return null;
        }

        var copies = await query.Query<SubstanceCopyDocument>()
            .Where(copy => copy.SubstanceId == substanceId)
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

    public async Task<SubstanceCopySummary?> GetCopyAsync(Guid copyId, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<SubstanceCopyDocument>(copyId, cancellationToken) is { } copy
            ? await SummarizeAsync(query, copy, cancellationToken)
            : null;
    }

    public Task<SubstanceResult<SubstanceCopySummary>> DeactivateCopyAsync(Guid copyId,
        CancellationToken cancellationToken = default) =>
        SetActiveAsync(copyId, active: false, cancellationToken);

    public Task<SubstanceResult<SubstanceCopySummary>> ReactivateCopyAsync(Guid copyId,
        CancellationToken cancellationToken = default) =>
        SetActiveAsync(copyId, active: true, cancellationToken);

    private async Task<SubstanceResult<SubstanceCopySummary>> SetActiveAsync(Guid copyId, bool active,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<SubstanceCopyDocument>(copyId, cancellationToken);
        if (stream.Aggregate is not { } current)
        {
            return SubstanceResult<SubstanceCopySummary>.Failure(SubstanceOutcome.NotFound);
        }

        if (current.IsActive != active)
        {
            var now = timeProvider.GetUtcNow();
            stream.AppendOne(active
                ? new SubstanceCopyReactivated(copyId, current.SubstanceId, now)
                : new SubstanceCopyDeactivated(copyId, current.SubstanceId, now));
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return SubstanceResult<SubstanceCopySummary>.Failure(SubstanceOutcome.ConcurrentChange);
            }
        }

        var saved = await session.LoadAsync<SubstanceCopyDocument>(copyId, CancellationToken.None);
        return SubstanceResult<SubstanceCopySummary>.Success(await SummarizeAsync(session, saved!, CancellationToken.None));
    }

    private static async Task<SubstanceCopySummary> SummarizeAsync(
        IQuerySession session, SubstanceCopyDocument copy, CancellationToken cancellationToken) =>
        ToSummary(copy, await AdministratorNames.LoadAsync(session, [copy.PrintedBy, copy.ChangedBy], cancellationToken));

    private static SubstanceCopySummary ToSummary(SubstanceCopyDocument copy, AdministratorNames administrators) =>
        new(
            copy.Id,
            ItemCopyCodes.Format(copy.Id),
            copy.SubstanceId,
            copy.PrintId,
            copy.PrintedAtUtc,
            administrators.Describe(copy.PrintedBy),
            copy.IsActive,
            copy.ChangedAtUtc,
            administrators.Describe(copy.ChangedBy));
}
