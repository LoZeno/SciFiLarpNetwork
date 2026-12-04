using JasperFx;
using Marten;
using SciFiLarpNetwork.Backend.Application.Conditions;
using SciFiLarpNetwork.Backend.Domain.Events.ConditionEvents;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Catalogs;
using SciFiLarpNetwork.Backend.Infrastructure.Conditions.ConditionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Conditions;

internal sealed class ConditionService(AttributedSessionFactory sessions, TimeProvider timeProvider) : IConditionService
{
    public async Task<IReadOnlyList<ConditionSummary>> GetConditionsAsync(bool includeArchived,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        IQueryable<ConditionDocument> conditions = query.Query<ConditionDocument>();
        if (!includeArchived)
        {
            conditions = conditions.Where(condition => !condition.IsArchived);
        }

        return (await conditions.ToListAsync(cancellationToken))
            .OrderBy(condition => condition.NormalizedName, StringComparer.Ordinal)
            .Select(ToSummary)
            .ToArray();
    }

    public async Task<ConditionSummary?> GetConditionAsync(Guid conditionId, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<ConditionDocument>(conditionId, cancellationToken) is { } condition
            ? ToSummary(condition)
            : null;
    }

    public async Task<ConditionResult<ConditionSummary>> CreateConditionAsync(ConditionDefinition definition,
        CancellationToken cancellationToken = default)
    {
        if (ConditionDefinitionValidator.Validate(definition) is var invalid and not ConditionOutcome.Succeeded)
        {
            return ConditionResult<ConditionSummary>.Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var normalizedName = CatalogNames.Normalize(definition.Name);
        if (await IsNameUsedAsync(session, normalizedName, exceptId: null, cancellationToken))
        {
            return ConditionResult<ConditionSummary>.Failure(ConditionOutcome.NameAlreadyUsed);
        }

        var conditionId = Guid.NewGuid();
        session.Events.StartStream<ConditionDocument>(conditionId, new ConditionCreated(
            conditionId,
            definition.Name.Trim(),
            normalizedName,
            definition.Description.Trim(),
            timeProvider.GetUtcNow()));
        return await SaveAsync(session, conditionId, cancellationToken);
    }

    public async Task<ConditionResult<ConditionSummary>> UpdateConditionAsync(
        Guid conditionId,
        long expectedVersion,
        ConditionDefinition definition,
        CancellationToken cancellationToken = default)
    {
        if (ConditionDefinitionValidator.Validate(definition) is var invalid and not ConditionOutcome.Succeeded)
        {
            return ConditionResult<ConditionSummary>.Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var (fetch, stream) = await session.FetchForEditAsync<ConditionDocument>(conditionId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return ConditionResult<ConditionSummary>.Failure(ToOutcome(fetch));
        }

        var normalizedName = CatalogNames.Normalize(definition.Name);
        if (await IsNameUsedAsync(session, normalizedName, conditionId, cancellationToken))
        {
            return ConditionResult<ConditionSummary>.Failure(ConditionOutcome.NameAlreadyUsed);
        }

        var name = definition.Name.Trim();
        var description = definition.Description.Trim();
        if (current.Name == name && current.Description == description)
        {
            return ConditionResult<ConditionSummary>.Success(ToSummary(current));
        }

        stream.AppendOne(new ConditionDetailsChanged(conditionId, name, normalizedName, description, timeProvider.GetUtcNow()));
        return await SaveAsync(session, conditionId, cancellationToken);
    }

    public Task<ConditionResult<ConditionSummary>> ArchiveConditionAsync(Guid conditionId,
        CancellationToken cancellationToken = default) =>
        SetArchivedAsync(conditionId, archived: true, cancellationToken);

    public Task<ConditionResult<ConditionSummary>> UnarchiveConditionAsync(Guid conditionId,
        CancellationToken cancellationToken = default) =>
        SetArchivedAsync(conditionId, archived: false, cancellationToken);

    private async Task<ConditionResult<ConditionSummary>> SetArchivedAsync(Guid conditionId, bool archived,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<ConditionDocument>(conditionId, cancellationToken);
        if (stream.Aggregate is not { } current)
        {
            return ConditionResult<ConditionSummary>.Failure(ConditionOutcome.NotFound);
        }

        if (current.IsArchived == archived)
        {
            return ConditionResult<ConditionSummary>.Success(ToSummary(current));
        }

        var now = timeProvider.GetUtcNow();
        stream.AppendOne(archived ? new ConditionArchived(conditionId, now) : new ConditionUnarchived(conditionId, now));
        return await SaveAsync(session, conditionId, cancellationToken);
    }

    private static ConditionOutcome ToOutcome(EditFetch fetch) =>
        fetch == EditFetch.StaleVersion ? ConditionOutcome.StaleVersion : ConditionOutcome.NotFound;

    private static Task<bool> IsNameUsedAsync(IQuerySession session, string normalizedName, Guid? exceptId,
        CancellationToken cancellationToken)
    {
        var sameName = session.Query<ConditionDocument>().Where(condition => condition.NormalizedName == normalizedName);
        return exceptId is { } excluded
            ? sameName.Where(condition => condition.Id != excluded).AnyAsync(cancellationToken)
            : sameName.AnyAsync(cancellationToken);
    }

    private static async Task<ConditionResult<ConditionSummary>> SaveAsync(IDocumentSession session, Guid conditionId,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return ConditionResult<ConditionSummary>.Failure(ConditionOutcome.StaleVersion);
            }
        }
        catch (DocumentAlreadyExistsException)
        {
            // The unique index on NormalizedName rejects a concurrent command that claimed the same name.
            return ConditionResult<ConditionSummary>.Failure(ConditionOutcome.NameAlreadyUsed);
        }

        // Once committed, a cancelled read-back must not look like a failed command.
        var saved = await session.LoadAsync<ConditionDocument>(conditionId, CancellationToken.None);
        return ConditionResult<ConditionSummary>.Success(ToSummary(saved!));
    }

    private static ConditionSummary ToSummary(ConditionDocument condition) =>
        new(condition.Id, condition.Name, condition.Description, condition.IsArchived, condition.Version);
}
