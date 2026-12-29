using JasperFx;
using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Domain.Datapads;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads.DatapadDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Items;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>
/// A datapad is its own stream, started with the identifier the client chose, so a repeated creation collides with the
/// datapad already created. Unique indexes on the normalized name and on the access code reject a concurrent command
/// that claimed the same name or code.
/// </summary>
internal sealed class DatapadService(AttributedSessionFactory sessions, TimeProvider timeProvider) : IDatapadService
{
    /// <summary>A random code is drawn again when it is already used; a run of collisions this long is not expected.</summary>
    private const int AccessCodeAttempts = 5;

    public async Task<DatapadPage> GetDatapadsAsync(DatapadQuery query, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        IQueryable<DatapadDocument> datapads = session.Query<DatapadDocument>();
        if (!query.IncludeArchived)
        {
            datapads = datapads.Where(datapad => !datapad.IsArchived);
        }

        if (ItemSearch.Normalize(query.Search) is { } search)
        {
            datapads = datapads.Where(datapad => datapad.SearchText.Contains(search));
        }

        var page = await datapads
            .OrderBy(datapad => datapad.NormalizedName)
            .ThenBy(datapad => datapad.Id)
            .Select(datapad => new DatapadSummary(datapad.Id, datapad.Name, datapad.AccessCode, datapad.HackingDifficulty,
                datapad.IsArchived))
            .ToExistingPageAsync(query.PageNumber, DatapadQuery.PageSize, cancellationToken);
        return new DatapadPage(
            [.. page],
            (int)page.PageNumber,
            Math.Max(1, (int)page.PageCount),
            page.TotalItemCount);
    }

    public async Task<DatapadDetails?> GetDatapadAsync(Guid datapadId, CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        return await session.LoadAsync<DatapadDocument>(datapadId, cancellationToken) is { } datapad
            ? DatapadTrees.ToDetails(datapad)
            : null;
    }

    public async Task<DatapadResult<DatapadDetails>> CreateDatapadAsync(Guid datapadId, DatapadDefinition definition,
        CancellationToken cancellationToken = default)
    {
        if (datapadId == Guid.Empty)
        {
            return Failure(DatapadOutcome.InvalidId);
        }

        if (DatapadValidator.Validate(definition, isCreation: true) is { } invalid)
        {
            return Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        if (await session.LoadAsync<DatapadDocument>(datapadId, cancellationToken) is { } existing)
        {
            return Repeated(existing, definition);
        }

        var normalizedName = CatalogNames.Normalize(definition.Name!);
        if (await IsNameUsedAsync(session, normalizedName, datapadId, cancellationToken))
        {
            return Failure(DatapadOutcome.NameAlreadyUsed);
        }

        if (await ChooseAccessCodeAsync(session, definition.AccessCode, datapadId, cancellationToken) is not { } accessCode)
        {
            return Failure(DatapadOutcome.AccessCodeAlreadyUsed);
        }

        session.Events.StartStream<DatapadDocument>(datapadId, new DatapadCreated(
            datapadId,
            definition.Name!.Trim(),
            normalizedName,
            ItemTexts.Normalize(definition.Description),
            accessCode,
            definition.HackingDifficulty,
            definition.IsReadWrite,
            timeProvider.GetUtcNow()));
        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return await AfterLostCreationAsync(datapadId, definition, DatapadOutcome.ConcurrentChange, cancellationToken);
            }
        }
        catch (ExistingStreamIdCollisionException)
        {
            return await AfterLostCreationAsync(datapadId, definition, DatapadOutcome.IdInUse, cancellationToken);
        }
        catch (DocumentAlreadyExistsException)
        {
            return Failure(await NameOrAccessCodeConflictAsync(datapadId, normalizedName));
        }

        return await SavedAsync(session, datapadId);
    }

    public async Task<DatapadResult<DatapadDetails>> UpdateDatapadAsync(Guid datapadId, long expectedVersion,
        DatapadDefinition definition, CancellationToken cancellationToken = default)
    {
        if (DatapadValidator.Validate(definition, isCreation: false) is { } invalid)
        {
            return Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<DatapadDocument>(datapadId, cancellationToken);
        if (stream.Aggregate is not { } current)
        {
            return Failure(DatapadOutcome.NotFound);
        }

        if (current.DetailsVersion != expectedVersion)
        {
            return Failure(DatapadOutcome.ConcurrentChange);
        }

        var normalizedName = CatalogNames.Normalize(definition.Name!);
        if (await IsNameUsedAsync(session, normalizedName, datapadId, cancellationToken))
        {
            return Failure(DatapadOutcome.NameAlreadyUsed);
        }

        var accessCode = DatapadAccessCodes.Normalize(definition.AccessCode!);
        if (await IsAccessCodeUsedAsync(session, accessCode, datapadId, cancellationToken))
        {
            return Failure(DatapadOutcome.AccessCodeAlreadyUsed);
        }

        var changed = new DatapadDetailsChanged(
            datapadId,
            definition.Name!.Trim(),
            normalizedName,
            ItemTexts.Normalize(definition.Description),
            accessCode,
            definition.HackingDifficulty,
            definition.IsReadWrite,
            timeProvider.GetUtcNow());
        if (SameDetails(current, changed))
        {
            return DatapadResult<DatapadDetails>.Success(DatapadTrees.ToDetails(current));
        }

        stream.AppendOne(changed);
        return await CommitAsync(session, datapadId, normalizedName, cancellationToken);
    }

    public Task<DatapadResult<DatapadDetails>> ArchiveDatapadAsync(Guid datapadId, CancellationToken cancellationToken = default) =>
        SetArchivedAsync(datapadId, archived: true, cancellationToken);

    public Task<DatapadResult<DatapadDetails>> UnarchiveDatapadAsync(Guid datapadId,
        CancellationToken cancellationToken = default) =>
        SetArchivedAsync(datapadId, archived: false, cancellationToken);

    private async Task<DatapadResult<DatapadDetails>> SetArchivedAsync(Guid datapadId, bool archived,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<DatapadDocument>(datapadId, cancellationToken);
        if (stream.Aggregate is not { } current)
        {
            return Failure(DatapadOutcome.NotFound);
        }

        if (current.IsArchived == archived)
        {
            return DatapadResult<DatapadDetails>.Success(DatapadTrees.ToDetails(current));
        }

        var now = timeProvider.GetUtcNow();
        stream.AppendOne(archived ? new DatapadArchived(datapadId, now) : new DatapadUnarchived(datapadId, now));
        return await session.TrySaveChangesAsync(cancellationToken)
            ? await SavedAsync(session, datapadId)
            : Failure(DatapadOutcome.ConcurrentChange);
    }

    private async Task<DatapadResult<DatapadDetails>> CommitAsync(IDocumentSession session, Guid datapadId,
        string normalizedName, CancellationToken cancellationToken)
    {
        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                return Failure(DatapadOutcome.ConcurrentChange);
            }
        }
        catch (DocumentAlreadyExistsException)
        {
            return Failure(await NameOrAccessCodeConflictAsync(datapadId, normalizedName));
        }

        return await SavedAsync(session, datapadId);
    }

    /// <summary>
    /// After a creation lost a race: when the same request committed first, it is answered as a repeated request.
    /// </summary>
    private async Task<DatapadResult<DatapadDetails>> AfterLostCreationAsync(Guid datapadId, DatapadDefinition definition,
        DatapadOutcome otherwise, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<DatapadDocument>(datapadId, cancellationToken) is { } committed
            ? Repeated(committed, definition)
            : Failure(otherwise);
    }

    /// <summary>A blank access code in the repeated request matches the code the server chose.</summary>
    private static DatapadResult<DatapadDetails> Repeated(DatapadDocument existing, DatapadDefinition definition) =>
        existing.Name == definition.Name!.Trim() &&
        existing.Description == ItemTexts.Normalize(definition.Description) &&
        (string.IsNullOrWhiteSpace(definition.AccessCode) ||
         existing.AccessCode == DatapadAccessCodes.Normalize(definition.AccessCode)) &&
        existing.HackingDifficulty == definition.HackingDifficulty &&
        existing.IsReadWrite == definition.IsReadWrite
            ? DatapadResult<DatapadDetails>.Success(DatapadTrees.ToDetails(existing))
            : Failure(DatapadOutcome.IdInUse);

    /// <summary>The typed code when it is free; otherwise a random free code when none was typed.</summary>
    private static async Task<string?> ChooseAccessCodeAsync(IQuerySession session, string? typed, Guid datapadId,
        CancellationToken cancellationToken)
    {
        if (!string.IsNullOrWhiteSpace(typed))
        {
            var code = DatapadAccessCodes.Normalize(typed);
            return await IsAccessCodeUsedAsync(session, code, datapadId, cancellationToken) ? null : code;
        }

        for (var attempt = 0; attempt < AccessCodeAttempts; attempt++)
        {
            var code = DatapadAccessCodes.NewCode();
            if (!await IsAccessCodeUsedAsync(session, code, datapadId, cancellationToken))
            {
                return code;
            }
        }

        return null;
    }

    private static bool SameDetails(DatapadDocument current, DatapadDetailsChanged changed) =>
        current.Name == changed.Name &&
        current.Description == changed.Description &&
        current.AccessCode == changed.AccessCode &&
        current.HackingDifficulty == changed.HackingDifficulty &&
        current.IsReadWrite == changed.IsReadWrite;

    private static Task<bool> IsNameUsedAsync(IQuerySession session, string normalizedName, Guid datapadId,
        CancellationToken cancellationToken) =>
        session.Query<DatapadDocument>()
            .AnyAsync(datapad => datapad.NormalizedName == normalizedName && datapad.Id != datapadId, cancellationToken);

    private static Task<bool> IsAccessCodeUsedAsync(IQuerySession session, string accessCode, Guid datapadId,
        CancellationToken cancellationToken) =>
        session.Query<DatapadDocument>()
            .AnyAsync(datapad => datapad.AccessCode == accessCode && datapad.Id != datapadId, cancellationToken);

    /// <summary>After a unique index rejected a commit: the name, when another datapad now has it; otherwise the code.</summary>
    private async Task<DatapadOutcome> NameOrAccessCodeConflictAsync(Guid datapadId, string normalizedName)
    {
        await using var query = sessions.QuerySession();
        return await IsNameUsedAsync(query, normalizedName, datapadId, CancellationToken.None)
            ? DatapadOutcome.NameAlreadyUsed
            : DatapadOutcome.AccessCodeAlreadyUsed;
    }

    /// <summary>The committed datapad. Once committed, a cancelled read-back must not look like a failed command.</summary>
    private static async Task<DatapadResult<DatapadDetails>> SavedAsync(IQuerySession session, Guid datapadId)
    {
        var saved = await session.LoadAsync<DatapadDocument>(datapadId, CancellationToken.None);
        return DatapadResult<DatapadDetails>.Success(DatapadTrees.ToDetails(saved!));
    }

    private static DatapadResult<DatapadDetails> Failure(DatapadOutcome outcome) =>
        DatapadResult<DatapadDetails>.Failure(outcome);
}
