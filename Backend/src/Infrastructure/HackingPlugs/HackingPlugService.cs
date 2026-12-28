using JasperFx;
using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.HackingPlugs;
using SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Catalogs;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;

/// <summary>
/// Each plug is its own event stream, where its uses go too, so an edit based on an older number of uses is refused.
/// </summary>
internal sealed class HackingPlugService(AttributedSessionFactory sessions, TimeProvider timeProvider) : IHackingPlugService
{
    public async Task<IReadOnlyList<PlugSummary>> GetPlugsAsync(bool includeArchived,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        IQueryable<HackingPlugDocument> plugs = query.Query<HackingPlugDocument>();
        if (!includeArchived)
        {
            plugs = plugs.Where(plug => !plug.IsArchived);
        }

        var found = await plugs.ToListAsync(cancellationToken);
        var withCode = (await query.Query<HackingPlugSecretDocument>().Select(secret => secret.Id).ToListAsync(cancellationToken))
            .ToHashSet();
        return
        [
            .. found
                .OrderBy(plug => plug.NormalizedName, StringComparer.Ordinal)
                .Select(plug => ToSummary(plug, withCode.Contains(plug.Id)))
        ];
    }

    public async Task<PlugSummary?> GetPlugAsync(Guid plugId, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<HackingPlugDocument>(plugId, cancellationToken) is { } plug
            ? await ReadSummaryAsync(query, plug, cancellationToken)
            : null;
    }

    public async Task<PlugResult<PlugSummary>> CreatePlugAsync(Guid plugId, PlugDefinition definition,
        CancellationToken cancellationToken = default)
    {
        if (plugId == Guid.Empty)
        {
            return Failure<PlugSummary>(PlugOutcome.InvalidPlugId);
        }

        if (PlugDefinitionValidator.Validate(definition, previousMode: null) is var invalid and not PlugOutcome.Succeeded)
        {
            return Failure<PlugSummary>(invalid);
        }

        await using var session = sessions.OpenSession();
        if (await session.LoadAsync<HackingPlugDocument>(plugId, cancellationToken) is { } existing)
        {
            return await RepeatedAsync(session, existing, definition, cancellationToken);
        }

        var normalizedName = CatalogNames.Normalize(definition.Name);
        if (await IsNameUsedAsync(session, normalizedName, plugId, cancellationToken))
        {
            return Failure<PlugSummary>(PlugOutcome.NameAlreadyUsed);
        }

        session.Events.StartStream<HackingPlugDocument>(plugId, new HackingPlugCreated(plugId, definition.Name.Trim(),
            normalizedName, definition.Power, definition.UsageMode, definition.RemainingUses, timeProvider.GetUtcNow()));
        try
        {
            await session.SaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is ExistingStreamIdCollisionException or DocumentAlreadyExistsException)
        {
            return await ExplainLostCreationAsync(plugId, definition, exception, cancellationToken);
        }

        return Success(await ReadSavedAsync(session, plugId));
    }

    public async Task<PlugResult<PlugSummary>> UpdatePlugAsync(Guid plugId, long expectedVersion, PlugDefinition definition,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var (fetch, stream) = await session.FetchForEditAsync<HackingPlugDocument>(plugId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return Failure<PlugSummary>(ToOutcome(fetch));
        }

        if (PlugDefinitionValidator.Validate(definition, current.UsageMode) is var invalid and not PlugOutcome.Succeeded)
        {
            return Failure<PlugSummary>(invalid);
        }

        var normalizedName = CatalogNames.Normalize(definition.Name);
        if (await IsNameUsedAsync(session, normalizedName, plugId, cancellationToken))
        {
            return Failure<PlugSummary>(PlugOutcome.NameAlreadyUsed);
        }

        if (HasValues(current, definition))
        {
            return Success(await ReadSummaryAsync(session, current, cancellationToken));
        }

        stream.AppendOne(new HackingPlugDetailsChanged(plugId, definition.Name.Trim(), normalizedName, definition.Power,
            definition.UsageMode, definition.RemainingUses, timeProvider.GetUtcNow()));
        try
        {
            return await session.TrySaveChangesAsync(cancellationToken)
                ? Success(await ReadSavedAsync(session, plugId))
                : Failure<PlugSummary>(PlugOutcome.StaleVersion);
        }
        catch (DocumentAlreadyExistsException)
        {
            // Another plug took the name at the same moment, by the unique index on NormalizedName.
            return Failure<PlugSummary>(PlugOutcome.NameAlreadyUsed);
        }
    }

    public Task<PlugResult<PlugSummary>> ArchivePlugAsync(Guid plugId, CancellationToken cancellationToken = default) =>
        SetArchivedAsync(plugId, archived: true, cancellationToken);

    public Task<PlugResult<PlugSummary>> UnarchivePlugAsync(Guid plugId, CancellationToken cancellationToken = default) =>
        SetArchivedAsync(plugId, archived: false, cancellationToken);

    private async Task<PlugResult<PlugSummary>> SetArchivedAsync(Guid plugId, bool archived, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<HackingPlugDocument>(plugId, cancellationToken);
        if (stream.Aggregate is not { } current)
        {
            return Failure<PlugSummary>(PlugOutcome.NotFound);
        }

        if (current.IsArchived == archived)
        {
            return Success(await ReadSummaryAsync(session, current, cancellationToken));
        }

        var now = timeProvider.GetUtcNow();
        stream.AppendOne(archived ? new HackingPlugArchived(plugId, now) : new HackingPlugUnarchived(plugId, now));
        return await session.TrySaveChangesAsync(cancellationToken)
            ? Success(await ReadSavedAsync(session, plugId))
            : Failure<PlugSummary>(PlugOutcome.StaleVersion);
    }

    /// <summary>
    /// Another copy of the creation was saved first, the identifier names another stream, or, by the unique index on
    /// NormalizedName, another plug took the name.
    /// </summary>
    private async Task<PlugResult<PlugSummary>> ExplainLostCreationAsync(Guid plugId, PlugDefinition definition,
        Exception loss, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        if (await query.LoadAsync<HackingPlugDocument>(plugId, cancellationToken) is { } first)
        {
            return await RepeatedAsync(query, first, definition, cancellationToken);
        }

        return Failure<PlugSummary>(loss is ExistingStreamIdCollisionException
            ? PlugOutcome.PlugIdInUse
            : PlugOutcome.NameAlreadyUsed);
    }

    private static async Task<PlugResult<PlugSummary>> RepeatedAsync(IQuerySession session, HackingPlugDocument existing,
        PlugDefinition definition, CancellationToken cancellationToken) =>
        HasValues(existing, definition)
            ? Success(await ReadSummaryAsync(session, existing, cancellationToken))
            : Failure<PlugSummary>(PlugOutcome.PlugIdInUse);

    private static bool HasValues(HackingPlugDocument plug, PlugDefinition definition) =>
        plug.Name == definition.Name.Trim() &&
        plug.Power == definition.Power &&
        plug.UsageMode == definition.UsageMode &&
        plug.RemainingUses == definition.RemainingUses;

    private static Task<bool> IsNameUsedAsync(IQuerySession session, string normalizedName, Guid exceptId,
        CancellationToken cancellationToken) =>
        session.Query<HackingPlugDocument>()
            .Where(plug => plug.NormalizedName == normalizedName && plug.Id != exceptId)
            .AnyAsync(cancellationToken);

    private static PlugOutcome ToOutcome(EditFetch fetch) =>
        fetch == EditFetch.StaleVersion ? PlugOutcome.StaleVersion : PlugOutcome.NotFound;

    /// <remarks>Not cancellable: once committed, a cancelled read-back must not look like a failed command.</remarks>
    private static async Task<PlugSummary> ReadSavedAsync(IQuerySession session, Guid plugId) =>
        await ReadSummaryAsync(session, (await session.LoadAsync<HackingPlugDocument>(plugId, CancellationToken.None))!,
            CancellationToken.None);

    private static async Task<PlugSummary> ReadSummaryAsync(IQuerySession session, HackingPlugDocument plug,
        CancellationToken cancellationToken) =>
        ToSummary(plug, await session.Query<HackingPlugSecretDocument>().AnyAsync(secret => secret.Id == plug.Id, cancellationToken));

    private static PlugResult<T> Success<T>(T value)
        where T : class => new(PlugOutcome.Succeeded, value);

    private static PlugResult<T> Failure<T>(PlugOutcome outcome)
        where T : class => new(outcome, null);

    private static PlugSummary ToSummary(HackingPlugDocument plug, bool hasCode) =>
        new(plug.Id, plug.Name, plug.Power.Kind, plug.Power.Level, plug.Power.BoostLevels, plug.Power.CeilingDifficulty,
            plug.UsageMode, plug.RemainingUses, plug.IsArchived, hasCode, plug.Version);
}
