using JasperFx;
using Marten;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories.CharacterCategoryDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Catalogs;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories;

/// <summary>
/// Species and character-type commands follow Marten's command handler workflow. The stream of a newly chosen baseline
/// talent or baseline skill is marked <c>AlwaysEnforceConsistency</c>, so archiving it before this command commits
/// rejects the commit. Edits never touch characters: they keep the baselines stored when the entry was picked.
/// </summary>
internal sealed class CharacterCategoryService(AttributedSessionFactory sessions, TimeProvider timeProvider)
    : ICharacterCategoryService
{
    public async Task<IReadOnlyList<CharacterCategorySummary>> GetEntriesAsync(
        CharacterCategoryList list,
        bool includeArchived,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        IQueryable<CharacterCategoryDocument> entries = query.Query<CharacterCategoryDocument>()
            .Where(entry => entry.List == list);
        if (!includeArchived)
        {
            entries = entries.Where(entry => !entry.IsArchived);
        }

        var documents = (await entries.ToListAsync(cancellationToken))
            .OrderBy(entry => entry.NormalizedName, StringComparer.Ordinal)
            .ToArray();
        return await ToSummariesAsync(query, documents, cancellationToken);
    }

    public async Task<CharacterCategorySummary?> GetEntryAsync(
        CharacterCategoryList list,
        Guid entryId,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<CharacterCategoryDocument>(entryId, cancellationToken) is { } entry &&
               entry.List == list
            ? (await ToSummariesAsync(query, [entry], cancellationToken))[0]
            : null;
    }

    public async Task<CatalogResult<CharacterCategorySummary>> CreateEntryAsync(
        CharacterCategoryList list,
        CharacterCategoryDefinition definition,
        CancellationToken cancellationToken = default)
    {
        if (CharacterCategoryDefinitionValidator.Validate(list, definition) is var invalid and not CatalogOutcome.Succeeded)
        {
            return CatalogResult<CharacterCategorySummary>.Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var normalizedName = CatalogNames.Normalize(definition.Name);
        if (await session.FindCategoryEntryAsync(list, normalizedName, cancellationToken) is not null)
        {
            return CatalogResult<CharacterCategorySummary>.Failure(CatalogOutcome.NameAlreadyUsed);
        }

        if (await LockNewBaselinesAsync(session, definition, current: null, cancellationToken) is var baselineOutcome
            and not CatalogOutcome.Succeeded)
        {
            return CatalogResult<CharacterCategorySummary>.Failure(baselineOutcome);
        }

        var entryId = Guid.NewGuid();
        session.Events.StartStream<CharacterCategoryDocument>(entryId, CharacterCategoryEvents.Of(list).Created(
            entryId, definition.Name.Trim(), normalizedName, definition, timeProvider.GetUtcNow()));
        return await SaveAsync(session, entryId, editedVersion: null, cancellationToken);
    }

    public async Task<CatalogResult<CharacterCategorySummary>> UpdateEntryAsync(
        CharacterCategoryList list,
        Guid entryId,
        long expectedVersion,
        CharacterCategoryDefinition definition,
        CancellationToken cancellationToken = default)
    {
        if (CharacterCategoryDefinitionValidator.Validate(list, definition) is var invalid and not CatalogOutcome.Succeeded)
        {
            return CatalogResult<CharacterCategorySummary>.Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var (fetch, stream) =
            await session.FetchForEditAsync<CharacterCategoryDocument>(entryId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current || current.List != list)
        {
            return CatalogResult<CharacterCategorySummary>.Failure(
                fetch == EditFetch.StaleVersion ? CatalogOutcome.StaleVersion : CatalogOutcome.NotFound);
        }

        var normalizedName = CatalogNames.Normalize(definition.Name);
        if (await session.FindCategoryEntryAsync(list, normalizedName, cancellationToken) is { } sameName &&
            sameName.Id != entryId)
        {
            return CatalogResult<CharacterCategorySummary>.Failure(CatalogOutcome.NameAlreadyUsed);
        }

        if (await LockNewBaselinesAsync(session, definition, current, cancellationToken) is var baselineOutcome
            and not CatalogOutcome.Succeeded)
        {
            return CatalogResult<CharacterCategorySummary>.Failure(baselineOutcome);
        }

        var name = definition.Name.Trim();
        if (current.Name == name && current.TalentLimit == definition.TalentLimit &&
            current.BaselineTalentId == definition.BaselineTalentId &&
            current.BaselineSkills.ToHashSet().SetEquals(definition.BaselineSkills))
        {
            return CatalogResult<CharacterCategorySummary>.Success(await ToSummaryAsync(session, current, cancellationToken));
        }

        stream.AppendOne(CharacterCategoryEvents.Of(list).DetailsChanged(
            entryId, name, normalizedName, definition, timeProvider.GetUtcNow()));
        return await SaveAsync(session, entryId, expectedVersion, cancellationToken);
    }

    public Task<CatalogResult<CharacterCategorySummary>> ArchiveEntryAsync(
        CharacterCategoryList list,
        Guid entryId,
        CancellationToken cancellationToken = default) =>
        SetArchivedAsync(list, entryId, archived: true, cancellationToken);

    public Task<CatalogResult<CharacterCategorySummary>> UnarchiveEntryAsync(
        CharacterCategoryList list,
        Guid entryId,
        CancellationToken cancellationToken = default) =>
        SetArchivedAsync(list, entryId, archived: false, cancellationToken);

    private async Task<CatalogResult<CharacterCategorySummary>> SetArchivedAsync(
        CharacterCategoryList list,
        Guid entryId,
        bool archived,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<CharacterCategoryDocument>(entryId, cancellationToken);
        if (stream.Aggregate is not { } current || current.List != list)
        {
            return CatalogResult<CharacterCategorySummary>.Failure(CatalogOutcome.NotFound);
        }

        if (current.IsArchived == archived)
        {
            return CatalogResult<CharacterCategorySummary>.Success(await ToSummaryAsync(session, current, cancellationToken));
        }

        var events = CharacterCategoryEvents.Of(list);
        var now = timeProvider.GetUtcNow();
        stream.AppendOne(archived ? events.Archived(entryId, now) : events.Unarchived(entryId, now));
        return await SaveAsync(session, entryId, editedVersion: null, cancellationToken);
    }

    /// <summary>
    /// Checks the definition's baseline talent and skills against the catalog. A baseline talent or skill archived
    /// after it was chosen is kept; a new choice must not be archived, and its stream is locked until the commit.
    /// Likewise a count above 1 kept after its skill stopped being multi-purchase may stay or drop, but not rise.
    /// </summary>
    private static async Task<CatalogOutcome> LockNewBaselinesAsync(
        IDocumentSession session,
        CharacterCategoryDefinition definition,
        CharacterCategoryDocument? current,
        CancellationToken cancellationToken)
    {
        var newTalent = definition.BaselineTalentId == current?.BaselineTalentId ? null : definition.BaselineTalentId;
        if (await LockNewBaselineTalentAsync(session, newTalent, cancellationToken) is var talentOutcome
            and not CatalogOutcome.Succeeded)
        {
            return talentOutcome;
        }

        var keptCounts = current?.BaselineSkills.ToDictionary(skill => skill.SkillId, skill => skill.Count) ?? [];
        foreach (var baseline in definition.BaselineSkills)
        {
            var isNew = !keptCounts.TryGetValue(baseline.SkillId, out var keptCount);
            var skill = await session.Events.FetchForWriting<SkillDocument>(baseline.SkillId, cancellationToken);
            switch (skill.Aggregate)
            {
                case null:
                    return CatalogOutcome.UnknownSkill;
                case { IsMultiPurchase: false } when baseline.Count > Math.Max(1, keptCount):
                    return CatalogOutcome.InvalidBaselineSkills;
                case { IsArchived: true } when isNew:
                    return CatalogOutcome.BaselineSkillArchived;
                default:
                    skill.AlwaysEnforceConsistency = isNew;
                    break;
            }
        }

        return CatalogOutcome.Succeeded;
    }

    /// <summary>A baseline talent archived after it was chosen is kept; a new choice must not be archived.</summary>
    private static async Task<CatalogOutcome> LockNewBaselineTalentAsync(
        IDocumentSession session,
        Guid? talentId,
        CancellationToken cancellationToken)
    {
        if (talentId is not { } id)
        {
            return CatalogOutcome.Succeeded;
        }

        var talent = await session.Events.FetchForWriting<TalentDocument>(id, cancellationToken);
        switch (talent.Aggregate)
        {
            case null:
                return CatalogOutcome.UnknownTalent;
            case { IsArchived: true }:
                return CatalogOutcome.BaselineTalentArchived;
            default:
                talent.AlwaysEnforceConsistency = true;
                return CatalogOutcome.Succeeded;
        }
    }

    private async Task<CatalogResult<CharacterCategorySummary>> SaveAsync(
        IDocumentSession session,
        Guid entryId,
        long? editedVersion,
        CancellationToken cancellationToken)
    {
        try
        {
            if (!await session.TrySaveChangesAsync(cancellationToken))
            {
                var loss = await CatalogWrites.LostRaceAsync<CharacterCategoryDocument>(
                    sessions, entryId, editedVersion, entry => entry.Version, cancellationToken);
                return CatalogResult<CharacterCategorySummary>.Failure(
                    loss == CommitLoss.StaleVersion ? CatalogOutcome.StaleVersion : CatalogOutcome.ConcurrentChange);
            }
        }
        catch (DocumentAlreadyExistsException)
        {
            // The unique index on the list and NormalizedName rejects a concurrent command that claimed the same name.
            return CatalogResult<CharacterCategorySummary>.Failure(CatalogOutcome.NameAlreadyUsed);
        }

        var saved = await session.LoadAsync<CharacterCategoryDocument>(entryId, cancellationToken);
        return CatalogResult<CharacterCategorySummary>.Success(await ToSummaryAsync(session, saved!, cancellationToken));
    }

    private static async Task<CharacterCategorySummary> ToSummaryAsync(
        IQuerySession session,
        CharacterCategoryDocument entry,
        CancellationToken cancellationToken) =>
        (await ToSummariesAsync(session, [entry], cancellationToken))[0];

    private static async Task<IReadOnlyList<CharacterCategorySummary>> ToSummariesAsync(
        IQuerySession session,
        CharacterCategoryDocument[] entries,
        CancellationToken cancellationToken)
    {
        var talentIds = entries.Select(entry => entry.BaselineTalentId).OfType<Guid>().Distinct().ToArray();
        var talents = talentIds.Length == 0
            ? new Dictionary<Guid, TalentDocument>()
            : (await session.LoadManyAsync<TalentDocument>(cancellationToken, talentIds)).ToDictionary(talent => talent.Id);
        var skillIds = entries.SelectMany(entry => entry.BaselineSkillIds).Distinct().ToArray();
        var skills = skillIds.Length == 0
            ? new Dictionary<Guid, SkillDocument>()
            : (await session.LoadManyAsync<SkillDocument>(cancellationToken, skillIds)).ToDictionary(skill => skill.Id);
        return entries.Select(entry => entry.ToSummary(talents, skills)).ToArray();
    }
}
