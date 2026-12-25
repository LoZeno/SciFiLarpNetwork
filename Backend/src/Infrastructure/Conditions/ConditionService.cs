using JasperFx;
using Marten;
using SciFiLarpNetwork.Backend.Application.Conditions;
using SciFiLarpNetwork.Backend.Domain.Conditions;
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
        var codes = StoredCodes(definition);
        if (await FindCodeHolderAsync(session, codes, conditionId, cancellationToken) is { } holder)
        {
            return ConditionResult<ConditionSummary>.SampleCodeAlreadyUsed(holder);
        }

        var now = timeProvider.GetUtcNow();
        session.Events.StartStream<ConditionDocument>(conditionId,
        [
            new ConditionCreated(conditionId, definition.Name.Trim(), normalizedName, definition.Description.Trim(), now),
            .. CodeChanges(conditionId, [], codes, now)
        ]);
        return await SaveAsync(session, conditionId, codes, cancellationToken);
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

        var codes = StoredCodes(definition);
        if (await FindCodeHolderAsync(session, codes, conditionId, cancellationToken) is { } holder)
        {
            return ConditionResult<ConditionSummary>.SampleCodeAlreadyUsed(holder);
        }

        var name = definition.Name.Trim();
        var description = definition.Description.Trim();
        var now = timeProvider.GetUtcNow();
        object[] changes =
        [
            .. current.Name == name && current.Description == description
                ? Array.Empty<object>()
                : [new ConditionDetailsChanged(conditionId, name, normalizedName, description, now)],
            .. CodeChanges(conditionId, current.SampleCodes, codes, now)
        ];
        if (changes.Length == 0)
        {
            return ConditionResult<ConditionSummary>.Success(ToSummary(current));
        }

        stream.AppendMany(changes);
        return await SaveAsync(session, conditionId, codes, cancellationToken);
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
        return await SaveAsync(session, conditionId, [], cancellationToken);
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

    /// <summary>In alphabetical order, so two saves that take the same codes wait for each other instead of deadlocking.</summary>
    private static string[] StoredCodes(ConditionDefinition definition) =>
        [.. definition.SampleCodes.Select(SampleCodes.Normalize).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];

    private static IEnumerable<object> CodeChanges(Guid conditionId, IReadOnlyList<string> current,
        IReadOnlyList<string> wanted, DateTimeOffset now) =>
    [
        .. current.Except(wanted).Select(code => new ConditionSampleCodeRemoved(conditionId, code, now)),
        .. wanted.Except(current).Select(code => new ConditionSampleCodeAdded(conditionId, code, now))
    ];

    /// <returns>One of the codes that another condition has, with that condition, or <see langword="null"/>.</returns>
    private static async Task<SampleCodeHolder?> FindCodeHolderAsync(IQuerySession session, string[] codes, Guid conditionId,
        CancellationToken cancellationToken)
    {
        var used = await session.LoadManyAsync<ConditionSampleCodeDocument>(cancellationToken, codes);
        return used.FirstOrDefault(code => code.ConditionId != conditionId) is { } taken
               && await session.LoadAsync<ConditionDocument>(taken.ConditionId, cancellationToken) is { } holder
            ? new SampleCodeHolder(taken.Id, holder.Name)
            : null;
    }

    /// <param name="codes">The sample codes the save may add.</param>
    private async Task<ConditionResult<ConditionSummary>> SaveAsync(IDocumentSession session, Guid conditionId, string[] codes,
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
            // A concurrent command took one of the codes or, by the unique index on NormalizedName, the name.
            await using var query = sessions.QuerySession();
            if (await FindCodeHolderAsync(query, codes, conditionId, cancellationToken) is { } holder)
            {
                return ConditionResult<ConditionSummary>.SampleCodeAlreadyUsed(holder);
            }

            return ConditionResult<ConditionSummary>.Failure(ConditionOutcome.NameAlreadyUsed);
        }

        // Once committed, a cancelled read-back must not look like a failed command.
        var saved = await session.LoadAsync<ConditionDocument>(conditionId, CancellationToken.None);
        return ConditionResult<ConditionSummary>.Success(ToSummary(saved!));
    }

    private static ConditionSummary ToSummary(ConditionDocument condition) =>
        new(condition.Id, condition.Name, condition.Description, condition.SampleCodes, condition.IsArchived, condition.Version);
}
