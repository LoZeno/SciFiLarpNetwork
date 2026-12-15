using JasperFx;
using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Events.TalentEvents;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories.CharacterCategoryDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Catalogs;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Skills;

/// <summary>
/// Talent commands follow Marten's command handler workflow. Talent prerequisites share the skills' loop rules and
/// are serialized through the talents' own prerequisite-graph stream (<see cref="PrerequisiteGraph{TDocument}"/>).
/// Species and character types are never deleted, so a prerequisite on one only needs it to exist.
/// </summary>
internal sealed class TalentService(AttributedSessionFactory sessions, TimeProvider timeProvider) : ITalentService
{
    private static readonly PrerequisiteGraph<TalentDocument> Graph =
        new(PrerequisiteGraphDocument.TalentStreamId, talent => talent.PrerequisiteGroups);

    public async Task<IReadOnlyList<TalentSummary>> GetTalentsAsync(bool includeArchived, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        var talents = includeArchived
            ? await query.Query<TalentDocument>().ToListAsync(cancellationToken)
            : await query.Query<TalentDocument>().Where(talent => !talent.IsArchived).ToListAsync(cancellationToken);
        return talents
            .OrderBy(talent => talent.NormalizedName, StringComparer.Ordinal)
            .Select(talent => talent.ToSummary())
            .ToArray();
    }

    public async Task<TalentSummary?> GetTalentAsync(Guid talentId, CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return (await query.LoadAsync<TalentDocument>(talentId, cancellationToken))?.ToSummary();
    }

    public async Task<CatalogResult<TalentSummary>> CreateTalentAsync(TalentDefinition definition, CancellationToken cancellationToken = default)
    {
        var talentId = Guid.NewGuid();
        var prerequisites = ToPrerequisites(definition);
        if (Validate(talentId, definition, prerequisites) is var invalid and not CatalogOutcome.Succeeded)
        {
            return CatalogResult<TalentSummary>.Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var normalizedName = CatalogNames.Normalize(definition.Name);
        if (await IsNameUsedAsync(session, normalizedName, exceptTalentId: null, cancellationToken))
        {
            return CatalogResult<TalentSummary>.Failure(CatalogOutcome.NameAlreadyUsed);
        }

        if (await CheckCategoriesAsync(session, prerequisites, cancellationToken) is var categoryOutcome
            and not CatalogOutcome.Succeeded)
        {
            return CatalogResult<TalentSummary>.Failure(categoryOutcome);
        }

        // A new talent cannot be required by any existing talent, so it cannot close a loop; its prerequisites only need to exist.
        if (!await PrerequisiteGraph<TalentDocument>.AllExistAsync(session,
                PrerequisiteGroups.Referenced(prerequisites.Groups), cancellationToken))
        {
            return CatalogResult<TalentSummary>.Failure(CatalogOutcome.UnknownPrerequisite);
        }

        session.Events.StartStream<TalentDocument>(
            talentId,
            new TalentCreated(talentId, definition.Name.Trim(), normalizedName, CatalogTexts.Normalize(definition.Description),
                prerequisites.SpeciesIds, prerequisites.CharacterTypeIds, prerequisites.Groups, timeProvider.GetUtcNow()));
        return await SaveAsync(session, talentId, editedVersion: null, cancellationToken);
    }

    public async Task<CatalogResult<TalentSummary>> UpdateTalentAsync(
        Guid talentId,
        long expectedVersion,
        TalentDefinition definition,
        CancellationToken cancellationToken = default)
    {
        var prerequisites = ToPrerequisites(definition);
        if (Validate(talentId, definition, prerequisites) is var invalid and not CatalogOutcome.Succeeded)
        {
            return CatalogResult<TalentSummary>.Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var (fetch, stream) = await session.FetchForEditAsync<TalentDocument>(talentId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return CatalogResult<TalentSummary>.Failure(
                fetch == EditFetch.StaleVersion ? CatalogOutcome.StaleVersion : CatalogOutcome.NotFound);
        }

        var normalizedName = CatalogNames.Normalize(definition.Name);
        if (await IsNameUsedAsync(session, normalizedName, talentId, cancellationToken))
        {
            return CatalogResult<TalentSummary>.Failure(CatalogOutcome.NameAlreadyUsed);
        }

        if (await CheckCategoriesAsync(session, prerequisites, cancellationToken) is var categoryOutcome
            and not CatalogOutcome.Succeeded)
        {
            return CatalogResult<TalentSummary>.Failure(categoryOutcome);
        }

        var now = timeProvider.GetUtcNow();
        var groupsChanged = !PrerequisiteWrites.SameGroups(current.PrerequisiteGroups, prerequisites.Groups);
        if (groupsChanged &&
            PrerequisiteWrites.ToCatalogOutcome(await Graph.LockAsync(session, talentId, prerequisites.Groups, now,
                cancellationToken)) is var graphOutcome and not CatalogOutcome.Succeeded)
        {
            return CatalogResult<TalentSummary>.Failure(graphOutcome);
        }

        var name = definition.Name.Trim();
        var description = CatalogTexts.Normalize(definition.Description);
        var detailsChanged = current.Name != name || current.Description != description;
        var prerequisitesChanged = groupsChanged ||
                                   !current.SpeciesIds.SequenceEqual(prerequisites.SpeciesIds) ||
                                   !current.CharacterTypeIds.SequenceEqual(prerequisites.CharacterTypeIds);
        if (!detailsChanged && !prerequisitesChanged)
        {
            return CatalogResult<TalentSummary>.Success(current.ToSummary());
        }

        if (detailsChanged)
        {
            stream.AppendOne(new TalentDetailsChanged(talentId, name, normalizedName, description, now));
        }

        if (prerequisitesChanged)
        {
            stream.AppendOne(new TalentPrerequisitesChanged(talentId, prerequisites.SpeciesIds,
                prerequisites.CharacterTypeIds, prerequisites.Groups, now));
        }

        return await SaveAsync(session, talentId, expectedVersion, cancellationToken);
    }

    public Task<CatalogResult<TalentSummary>> ArchiveTalentAsync(Guid talentId, CancellationToken cancellationToken = default) =>
        SetArchivedAsync(talentId, archived: true, cancellationToken);

    public Task<CatalogResult<TalentSummary>> UnarchiveTalentAsync(Guid talentId, CancellationToken cancellationToken = default) =>
        SetArchivedAsync(talentId, archived: false, cancellationToken);

    private async Task<CatalogResult<TalentSummary>> SetArchivedAsync(Guid talentId, bool archived, CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<TalentDocument>(talentId, cancellationToken);
        if (stream.Aggregate is not { } current)
        {
            return CatalogResult<TalentSummary>.Failure(CatalogOutcome.NotFound);
        }

        if (current.IsArchived == archived)
        {
            return CatalogResult<TalentSummary>.Success(current.ToSummary());
        }

        var now = timeProvider.GetUtcNow();
        stream.AppendOne(archived ? new TalentArchived(talentId, now) : new TalentUnarchived(talentId, now));
        return await SaveAsync(session, talentId, editedVersion: null, cancellationToken);
    }

    private static Prerequisites ToPrerequisites(TalentDefinition definition) =>
        new(
            definition.SpeciesIds.Distinct().ToArray(),
            definition.CharacterTypeIds.Distinct().ToArray(),
            PrerequisiteWrites.ToGroups(definition.PrerequisiteGroups));

    private static CatalogOutcome Validate(Guid talentId, TalentDefinition definition, Prerequisites prerequisites) =>
        TalentDefinitionValidator.Validate(definition) is var invalid and not CatalogOutcome.Succeeded
            ? invalid
            : PrerequisiteWrites.CheckStructure(talentId, prerequisites.Groups);

    private static async Task<CatalogOutcome> CheckCategoriesAsync(
        IQuerySession session,
        Prerequisites prerequisites,
        CancellationToken cancellationToken) =>
        !await AllInListAsync(session, CharacterCategoryList.Species, prerequisites.SpeciesIds, cancellationToken)
            ? CatalogOutcome.UnknownSpecies
            : !await AllInListAsync(session, CharacterCategoryList.CharacterType, prerequisites.CharacterTypeIds,
                cancellationToken)
                ? CatalogOutcome.UnknownCharacterType
                : CatalogOutcome.Succeeded;

    private static async Task<bool> AllInListAsync(
        IQuerySession session,
        CharacterCategoryList list,
        Guid[] entryIds,
        CancellationToken cancellationToken) =>
        entryIds.Length == 0 ||
        (await session.LoadManyAsync<CharacterCategoryDocument>(cancellationToken, entryIds))
        .Count(entry => entry.List == list) == entryIds.Length;

    private static Task<bool> IsNameUsedAsync(
        IQuerySession session,
        string normalizedName,
        Guid? exceptTalentId,
        CancellationToken cancellationToken)
    {
        var sameName = session.Query<TalentDocument>().Where(talent => talent.NormalizedName == normalizedName);
        return exceptTalentId is { } excluded
            ? sameName.Where(talent => talent.Id != excluded).AnyAsync(cancellationToken)
            : sameName.AnyAsync(cancellationToken);
    }

    /// <summary>
    /// A version-check rejection is <see cref="CatalogOutcome.StaleVersion"/> only when the edited talent itself moved
    /// on; otherwise the prerequisite graph changed first, which is <see cref="CatalogOutcome.ConcurrentChange"/>.
    /// </summary>
    private async Task<CatalogResult<TalentSummary>> SaveAsync(
        IDocumentSession session,
        Guid talentId,
        long? editedVersion,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                var loss = await CatalogWrites.LostRaceAsync<TalentDocument>(
                    sessions, talentId, editedVersion, talent => talent.Version, cancellationToken);
                return CatalogResult<TalentSummary>.Failure(
                    loss == CommitLoss.StaleVersion ? CatalogOutcome.StaleVersion
                        : CatalogOutcome.ConcurrentChange);
            }
        }
        catch (ExistingStreamIdCollisionException)
        {
            // Two first-ever talent prerequisite changes both started the prerequisite-graph stream; the later one lost.
            return CatalogResult<TalentSummary>.Failure(CatalogOutcome.ConcurrentChange);
        }
        catch (DocumentAlreadyExistsException)
        {
            // The unique index on NormalizedName rejects a concurrent command that claimed the same name.
            return CatalogResult<TalentSummary>.Failure(CatalogOutcome.NameAlreadyUsed);
        }

        var saved = await session.LoadAsync<TalentDocument>(talentId, cancellationToken);
        return CatalogResult<TalentSummary>.Success(saved!.ToSummary());
    }

    private sealed record Prerequisites(Guid[] SpeciesIds, Guid[] CharacterTypeIds, Guid[][] Groups);
}
