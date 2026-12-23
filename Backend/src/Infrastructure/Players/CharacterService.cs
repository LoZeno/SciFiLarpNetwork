using JasperFx.Events;
using Marten;
using Marten.Pagination;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterStatEvents;
using SciFiLarpNetwork.Backend.Domain.Events.PlayerEvents;
using SciFiLarpNetwork.Backend.Domain.Players;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories.CharacterCategoryDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Storages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

/// <summary>
/// Character commands follow Marten's command handler workflow: <c>FetchForWriting</c> on every stream the
/// decision depends on, then one <c>SaveChangesAsync</c>. Creating a character or making it Active appends to the
/// player's stream, so it conflicts with a concurrent deactivation of the player; a creation that loses such a race
/// is run again, and then sees the Inactive player. A newly chosen network's stream is
/// marked <c>AlwaysEnforceConsistency</c>; a network disabled or made default at the very moment of the commit can
/// still be kept, which the specification allows for networks that change after they were chosen. Inbox changes are
/// made by <see cref="CharacterNetworkWrites"/> in the same commit. A typed species or character type is resolved by
/// <see cref="CharacterCategoryPicks"/>; changing either is checked against the character's talents and skills.
/// </summary>
internal sealed class CharacterService(AttributedSessionFactory sessions, TimeProvider timeProvider) : ICharacterService
{
    public async Task<RosterPage<CharacterSummary>> SearchCharactersAsync(RosterQuery query,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        IQueryable<CharacterDocument> characters = session.Query<CharacterDocument>();
        if (!query.IncludeArchived)
        {
            characters = characters.Where(character => !character.IsArchived);
        }

        var search = RosterSearch.From(query.Search);
        if (await StorageLabelSearch.FindCharacterIdAsync(session, query.Search, cancellationToken) is { } labelled)
        {
            characters = characters.Where(character => character.Id == labelled);
        }
        else if (search is { NormalizedText: { } text, Number: { } number })
        {
            characters = characters.Where(character =>
                character.NormalizedName.Contains(text) || character.Number == number);
        }
        else if (search.NormalizedText is { } nameOnly)
        {
            characters = characters.Where(character => character.NormalizedName.Contains(nameOnly));
        }

        var page = await characters.OrderBy(character => character.Number)
            .ToPagedListAsync(query.PageNumber, RosterQuery.PageSize, cancellationToken);
        return RosterSearch.ToPage(page, await ToSummariesAsync(session, page.ToArray(), cancellationToken));
    }

    public async Task<RosterPage<CharacterSummary>> GetCharacterPageOfPlayerAsync(
        Guid playerId,
        bool includeArchived,
        int pageNumber,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        var characters = session.Query<CharacterDocument>().Where(character => character.PlayerId == playerId);
        if (!includeArchived)
        {
            characters = characters.Where(character => !character.IsArchived);
        }

        var page = await characters.OrderBy(character => character.Number)
            .ToPagedListAsync(pageNumber, RosterQuery.PageSize, cancellationToken);
        return RosterSearch.ToPage(page, await ToSummariesAsync(session, page.ToArray(), cancellationToken));
    }

    public async Task<CharacterSummary?> GetCharacterAsync(Guid characterId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        return await session.LoadAsync<CharacterDocument>(characterId, cancellationToken) is { } character
            ? (await ToSummariesAsync(session, [character], cancellationToken))[0]
            : null;
    }

    public async Task<RosterResult<CharacterSummary>> FindByQrIdentifierAsync(string identifier,
        CancellationToken cancellationToken = default)
    {
        if (!QrIdentifiers.TryNormalize(identifier, out var normalized))
        {
            return RosterResult<CharacterSummary>.Failure(RosterOutcome.InvalidQrIdentifier);
        }

        await using var session = sessions.QuerySession();
        var character = await session.Query<CharacterDocument>()
            .Where(character => character.QrIdentifier == normalized)
            .FirstOrDefaultAsync(cancellationToken);
        return character is null
            ? RosterResult<CharacterSummary>.Failure(RosterOutcome.NotFound)
            : RosterResult<CharacterSummary>.Success((await ToSummariesAsync(session, [character], cancellationToken))[0]);
    }

    public Task<RosterResult<CharacterSummary>> CreateCharacterAsync(
        Guid playerId,
        CharacterDefinition definition,
        CancellationToken cancellationToken = default) =>
        RosterWrites.RetryLostRacesAsync(() => CreateCharacterOnceAsync(playerId, definition, cancellationToken));

    private async Task<RosterResult<CharacterSummary>> CreateCharacterOnceAsync(
        Guid playerId,
        CharacterDefinition definition,
        CancellationToken cancellationToken)
    {
        if (CharacterDefinitionValidator.ValidateCreation(definition) is { } invalid)
        {
            return RosterResult<CharacterSummary>.Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var player = await session.Events.FetchForWriting<PlayerDocument>(playerId, cancellationToken);
        switch (player.Aggregate)
        {
            case null:
                return RosterResult<CharacterSummary>.Failure(RosterOutcome.NotFound);
            case { Status: PlayerStatus.Inactive }:
                return RosterResult<CharacterSummary>.Failure(RosterOutcome.PlayerInactive);
        }

        var kind = definition.Kind ?? (player.Aggregate.Type == PlayerType.Player ? CharacterKind.Pc : CharacterKind.Npc);
        if (kind == CharacterKind.Pc && !definition.HasDefaultNetwork)
        {
            return RosterResult<CharacterSummary>.Failure(RosterOutcome.DefaultNetworkRequired);
        }

        var characterId = Guid.NewGuid();
        var now = timeProvider.GetUtcNow();
        var (networkOutcome, _) =
            await session.ApplyNetworksAsync(characterId, definition.NetworkIds, definition, now, cancellationToken);
        if (networkOutcome != RosterOutcome.Succeeded)
        {
            return RosterResult<CharacterSummary>.Failure(networkOutcome);
        }

        var sequence = await session.FetchRunningNumbersAsync(RunningNumberDocument.CharacterSequenceId, cancellationToken);
        var (statOutcome, statValues) = await ResolveStatValuesAsync(session, definition, now, cancellationToken);
        if (statOutcome != RosterOutcome.Succeeded)
        {
            return RosterResult<CharacterSummary>.Failure(statOutcome);
        }

        var (categoryOutcome, species, characterType) = await PickCategoriesAsync(session, null, definition, now,
            cancellationToken);
        if (categoryOutcome != RosterOutcome.Succeeded)
        {
            return RosterResult<CharacterSummary>.Failure(categoryOutcome);
        }

        var number = sequence.IssueNext(characterId, now);
        player.AppendOne(new PlayerCharacterActivated(playerId, characterId, now));
        session.Events.StartStream<CharacterDocument>(
            characterId,
            new CharacterCreated(
                characterId,
                number,
                playerId,
                definition.Name.Trim(),
                CatalogNames.Normalize(definition.Name),
                CharacterTexts.Normalize(definition.Title),
                species,
                CharacterTexts.Normalize(definition.Gender),
                characterType,
                definition.ExperiencePoints,
                kind,
                definition.NetworkIds,
                kind == CharacterKind.Npc && !definition.HasDefaultNetwork,
                QrIdentifiers.Create(),
                statValues.Select(resolved => resolved.Value).ToArray(),
                now));
        return await SaveAsync(session, characterId, editedVersion: null, definition, cancellationToken);
    }

    public async Task<RosterResult<CharacterSummary>> UpdateCharacterAsync(
        Guid characterId,
        long expectedVersion,
        CharacterDefinition definition,
        CancellationToken cancellationToken = default)
    {
        if (CharacterDefinitionValidator.Validate(definition) is { } invalid)
        {
            return RosterResult<CharacterSummary>.Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var (fetchOutcome, stream) =
            await session.FetchExpectedAsync<CharacterDocument>(characterId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return RosterResult<CharacterSummary>.Failure(fetchOutcome);
        }

        if (await CharacterFreePoints.LeavesNegativeAsync(session, current, definition.ExperiencePoints, cancellationToken))
        {
            return RosterResult<CharacterSummary>.Failure(RosterOutcome.InsufficientFreePoints);
        }

        IEventStream<PlayerDocument>? activatingPlayer = null;
        if (definition.Status == CharacterStatus.Active && current.Status != CharacterStatus.Active)
        {
            (var activationOutcome, activatingPlayer) = await FetchActivePlayerAsync(session, current, cancellationToken);
            if (activationOutcome != RosterOutcome.Succeeded)
            {
                return RosterResult<CharacterSummary>.Failure(activationOutcome);
            }
        }

        var kind = definition.Kind ?? current.Kind;
        if (kind == CharacterKind.Pc && !definition.HasDefaultNetwork)
        {
            return RosterResult<CharacterSummary>.Failure(RosterOutcome.DefaultNetworkRequired);
        }

        var now = timeProvider.GetUtcNow();
        var addedNetworkIds = definition.NetworkIds.Except(current.NetworkIds).ToArray();
        var (networkOutcome, changedInboxIds) =
            await session.ApplyNetworksAsync(characterId, addedNetworkIds, definition, now, cancellationToken);
        if (networkOutcome != RosterOutcome.Succeeded)
        {
            return RosterResult<CharacterSummary>.Failure(networkOutcome);
        }

        activatingPlayer?.AppendOne(new PlayerCharacterActivated(current.PlayerId, characterId, now));
        AppendNetworkChanges(stream, current, kind, definition, now);
        if (changedInboxIds.Count > 0)
        {
            stream.AppendOne(new CharacterInboxesChanged(characterId, changedInboxIds, now));
        }

        var (statOutcome, statValues) = await ResolveStatValuesAsync(session, definition, now, cancellationToken);
        if (statOutcome != RosterOutcome.Succeeded)
        {
            return RosterResult<CharacterSummary>.Failure(statOutcome);
        }

        var (categoryOutcome, species, characterType) = await PickCategoriesAsync(session, current, definition, now,
            cancellationToken);
        if (categoryOutcome != RosterOutcome.Succeeded)
        {
            return RosterResult<CharacterSummary>.Failure(categoryOutcome);
        }

        if (await CheckCategoryChangeAsync(session, current, species, characterType, cancellationToken) is { } blocked)
        {
            return blocked;
        }

        AppendCategoryChanges(stream, current, species, characterType, now);
        AppendChanges(stream, current, definition, statValues, now);
        return await SaveAsync(session, characterId, expectedVersion, definition, cancellationToken);
    }

    public async Task<RosterResult<CharacterSummary>> RegenerateQrIdentifierAsync(Guid characterId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<CharacterDocument>(characterId, cancellationToken);
        if (stream.Aggregate is null)
        {
            return RosterResult<CharacterSummary>.Failure(RosterOutcome.NotFound);
        }

        stream.AppendOne(new CharacterQrIdentifierRegenerated(characterId, QrIdentifiers.Create(), timeProvider.GetUtcNow()));
        return await SaveAsync(session, characterId, editedVersion: null, definition: null, cancellationToken);
    }

    public async Task<RosterResult<CharacterSummary>> RemoveCredentialsAsync(Guid characterId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<CharacterDocument>(characterId, cancellationToken);
        if (stream.Aggregate is not { } current)
        {
            return RosterResult<CharacterSummary>.Failure(RosterOutcome.NotFound);
        }

        if (current.Credentials is not { } credentials)
        {
            return RosterResult<CharacterSummary>.Success(await ToSummaryAsync(session, current, cancellationToken));
        }

        stream.AppendOne(new CharacterCredentialsRemoved(characterId, credentials.CredentialsId, timeProvider.GetUtcNow()));
        session.Delete<CharacterPasswordDocument>(characterId);
        return await SaveAsync(session, characterId, editedVersion: null, definition: null, cancellationToken);
    }

    public async Task<RosterResult<CharacterSummary>> ArchiveCharacterAsync(Guid characterId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<CharacterDocument>(characterId, cancellationToken);
        switch (stream.Aggregate)
        {
            case null:
                return RosterResult<CharacterSummary>.Failure(RosterOutcome.NotFound);
            case { IsArchived: true } current:
                return RosterResult<CharacterSummary>.Success(await ToSummaryAsync(session, current, cancellationToken));
            case { Status: CharacterStatus.Active }:
                return RosterResult<CharacterSummary>.Failure(RosterOutcome.CharacterNotArchivable);
        }

        stream.AppendOne(new CharacterArchived(characterId, timeProvider.GetUtcNow()));
        return await SaveAsync(session, characterId, editedVersion: null, definition: null, cancellationToken);
    }

    public async Task<RosterResult<CharacterSummary>> UnarchiveCharacterAsync(Guid characterId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.OpenSession();
        var stream = await session.Events.FetchForWriting<CharacterDocument>(characterId, cancellationToken);
        switch (stream.Aggregate)
        {
            case null:
                return RosterResult<CharacterSummary>.Failure(RosterOutcome.NotFound);
            case { IsArchived: false } current:
                return RosterResult<CharacterSummary>.Success(await ToSummaryAsync(session, current, cancellationToken));
        }

        stream.AppendOne(new CharacterUnarchived(characterId, timeProvider.GetUtcNow()));
        return await SaveAsync(session, characterId, editedVersion: null, definition: null, cancellationToken);
    }

    /// <summary>
    /// Checks that an archived character is not made Active and that its player is Active, and takes the player's
    /// stream for writing: the activation is recorded there, so a concurrent deactivation of the player conflicts
    /// with this command.
    /// </summary>
    private static async Task<(RosterOutcome Outcome, IEventStream<PlayerDocument>? Player)> FetchActivePlayerAsync(
        IDocumentSession session,
        CharacterDocument character,
        CancellationToken cancellationToken)
    {
        if (character.IsArchived)
        {
            return (RosterOutcome.Archived, null);
        }

        var player = await session.Events.FetchForWriting<PlayerDocument>(character.PlayerId, cancellationToken);
        return player.Aggregate is { Status: PlayerStatus.Active }
            ? (RosterOutcome.Succeeded, player)
            : (RosterOutcome.PlayerInactive, null);
    }

    /// <summary>
    /// Checks the values for existing stats against their types, and defines each newly typed stat name that does
    /// not exist yet, with the typed value as its default for every character. A typed name that already exists uses
    /// that stat, which must have the same type; its default does not change.
    /// </summary>
    private static async Task<(RosterOutcome Outcome, IReadOnlyList<ResolvedStatValue> Values)> ResolveStatValuesAsync(
        IDocumentSession session,
        CharacterDefinition definition,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var statIds = definition.StatValues.Select(input => input.StatId).Distinct().ToArray();
        var stats = statIds.Length == 0
            ? []
            : await session.LoadManyAsync<CharacterStatDocument>(cancellationToken, statIds);
        if (stats.Count != statIds.Length)
        {
            return (RosterOutcome.UnknownStat, []);
        }

        var statsById = stats.ToDictionary(stat => stat.Id);
        if (definition.StatValues.Any(input => !CharacterStatValues.IsValid(statsById[input.StatId].Type, input.Number, input.Text)))
        {
            return (RosterOutcome.InvalidStatValue, []);
        }

        if (CharacterDefinitionValidator.ValidateNewStats(definition.NewStats) is { } invalid)
        {
            return (invalid, []);
        }

        var resolved = definition.StatValues
            .Select(input => new ResolvedStatValue(
                CharacterStatValues.Normalize(input.StatId, input.Number, input.Text),
                statsById[input.StatId].Type,
                statsById[input.StatId].DefaultValue()))
            .ToList();
        foreach (var newStat in definition.NewStats.DistinctBy(stat => CatalogNames.Normalize(stat.Name)))
        {
            var normalizedName = CatalogNames.Normalize(newStat.Name);
            var existing = await session.Query<CharacterStatDocument>()
                .Where(stat => stat.NormalizedName == normalizedName)
                .FirstOrDefaultAsync(cancellationToken);
            if (existing is not null && existing.Type != newStat.Type)
            {
                return (RosterOutcome.NameAlreadyUsed, []);
            }

            if (existing is { IsArchived: true })
            {
                return (RosterOutcome.StatArchived, []);
            }

            var statId = existing?.Id ?? Guid.NewGuid();
            var value = CharacterStatValues.Normalize(statId, newStat.Number, newStat.Text);
            if (existing is null)
            {
                session.Events.StartStream<CharacterStatDocument>(statId,
                    new CharacterStatDefined(statId, newStat.Name.Trim(), normalizedName, newStat.Type, value.Number,
                        value.Text, now));
            }

            resolved.Add(new ResolvedStatValue(value, newStat.Type, existing?.DefaultValue() ?? value));
        }

        return (RosterOutcome.Succeeded, resolved.DistinctBy(value => value.Value.StatId).ToArray());
    }

    private static void AppendNetworkChanges(
        IEventStream<CharacterDocument> stream,
        CharacterDocument current,
        CharacterKind kind,
        CharacterDefinition definition,
        DateTimeOffset now)
    {
        if (kind != current.Kind)
        {
            stream.AppendOne(new CharacterKindChanged(current.Id, kind, now));
        }

        var defaultNetworkRemoved = kind == CharacterKind.Npc && !definition.HasDefaultNetwork;
        if (!definition.NetworkIds.ToHashSet().SetEquals(current.NetworkIds) ||
            defaultNetworkRemoved != current.DefaultNetworkRemoved)
        {
            stream.AppendOne(new CharacterNetworksChanged(current.Id, definition.NetworkIds, defaultNetworkRemoved, now));
        }
    }

    private static async Task<(RosterOutcome Outcome, CharacterCategoryPick? Species, CharacterCategoryPick? CharacterType)>
        PickCategoriesAsync(
            IDocumentSession session,
            CharacterDocument? current,
            CharacterDefinition definition,
            DateTimeOffset now,
            CancellationToken cancellationToken)
    {
        var (speciesOutcome, species) = await session.PickCategoryAsync(CharacterCategoryList.Species, current?.Species,
            definition.Species, definition.SpeciesEntryId, now, cancellationToken);
        if (speciesOutcome != RosterOutcome.Succeeded)
        {
            return (speciesOutcome, null, null);
        }

        var (typeOutcome, characterType) = await session.PickCategoryAsync(CharacterCategoryList.CharacterType,
            current?.CharacterType, definition.CharacterType, definition.CharacterTypeEntryId, now, cancellationToken);
        return (typeOutcome, species, characterType);
    }

    /// <summary>
    /// A new species replaces the baseline skills from it, and a new character type the baseline talent from it. The
    /// change is refused while it would break a rule the skills window enforces: a skill bought through a lost baseline
    /// talent, a talent or skill that would stop meeting its prerequisites, or a bought skill that becomes a baseline
    /// skill and cannot be bought twice.
    /// </summary>
    private static async Task<RosterResult<CharacterSummary>?> CheckCategoryChangeAsync(
        IDocumentSession session,
        CharacterDocument current,
        CharacterCategoryPick? species,
        CharacterCategoryPick? characterType,
        CancellationToken cancellationToken)
    {
        if (species == current.Species && characterType == current.CharacterType)
        {
            return null;
        }

        var before = CharacterSkillCatalog.StateOf(current);
        var after = CharacterSkillCatalog.WithBaselinesOf(
            before with { SpeciesId = species?.EntryId, CharacterTypeId = characterType?.EntryId },
            species,
            characterType);
        var catalog = await CharacterSkillCatalog.LoadAsync(session, [before, after], cancellationToken);
        var finding = catalog.Check(current.ExperiencePoints, before, after);
        return finding.Problem == CharacterSkillProblem.None
            ? null
            : new RosterResult<CharacterSummary>(CharacterSkillOutcomes.ToOutcome(finding.Problem), null,
                await CharacterSkillRefusal.DescribeAsync(session, catalog, finding, before, after, cancellationToken));
    }

    private static void AppendCategoryChanges(
        IEventStream<CharacterDocument> stream,
        CharacterDocument current,
        CharacterCategoryPick? species,
        CharacterCategoryPick? characterType,
        DateTimeOffset now)
    {
        if (species != current.Species)
        {
            stream.AppendOne(new CharacterSpeciesChanged(current.Id, species, now));
        }

        if (characterType != current.CharacterType)
        {
            stream.AppendOne(new CharacterTypeChanged(current.Id, characterType, now));
        }
    }

    private static void AppendChanges(
        IEventStream<CharacterDocument> stream,
        CharacterDocument current,
        CharacterDefinition definition,
        IReadOnlyList<ResolvedStatValue> statValues,
        DateTimeOffset now)
    {
        var details = new CharacterDetailsChanged(
            current.Id,
            definition.Name.Trim(),
            CatalogNames.Normalize(definition.Name),
            CharacterTexts.Normalize(definition.Title),
            CharacterTexts.Normalize(definition.Gender),
            definition.ExperiencePoints,
            now);
        if (details.Name != current.Name ||
            details.Title != current.Title ||
            details.Gender != current.Gender ||
            details.ExperiencePoints != current.ExperiencePoints)
        {
            stream.AppendOne(details);
        }

        var deathDate = definition.Status == CharacterStatus.Dead ? definition.DeathDate : null;
        if (definition.Status != current.Status || deathDate != current.DeathDate)
        {
            stream.AppendOne(new CharacterStatusChanged(current.Id, definition.Status, deathDate, now));
        }

        var changedValues = statValues
            .Where(value => !SameValue(current, value))
            .Select(value => value.Value)
            .ToArray();
        if (changedValues.Length > 0)
        {
            stream.AppendOne(new CharacterStatValuesChanged(current.Id, changedValues, now));
        }
    }

    /// <summary>Whether the character already has the requested value, either its own or the stat's default.</summary>
    private static bool SameValue(CharacterDocument character, ResolvedStatValue requested)
    {
        var current = character.StatValues.FirstOrDefault(value => value.StatId == requested.Value.StatId)
                      ?? requested.Default;
        return requested.Type == CharacterStatType.Number
            ? current.Number == requested.Value.Number
            : current.Text == requested.Value.Text;
    }

    /// <summary>
    /// Commits the command. A version-check rejection is <see cref="RosterOutcome.StaleVersion"/> only when the edited
    /// character itself moved on from <paramref name="editedVersion"/>. A unique-index rejection is
    /// <see cref="RosterOutcome.NameAlreadyUsed"/> when a typed stat name was defined by another command first, and
    /// otherwise a concurrent change.
    /// </summary>
    private async Task<RosterResult<CharacterSummary>> SaveAsync(
        IDocumentSession session,
        Guid characterId,
        long? editedVersion,
        CharacterDefinition? definition,
        CancellationToken cancellationToken)
    {
        var outcome = await session.CommitAsync(
            () => LostRaceOutcomeAsync(characterId, editedVersion, cancellationToken),
            () => UniqueConflictOutcomeAsync(characterId, definition, cancellationToken),
            cancellationToken);
        if (outcome != RosterOutcome.Succeeded)
        {
            return RosterResult<CharacterSummary>.Failure(outcome);
        }

        var saved = await session.LoadAsync<CharacterDocument>(characterId, cancellationToken);
        return RosterResult<CharacterSummary>.Success(await ToSummaryAsync(session, saved!, cancellationToken));
    }

    private async Task<RosterOutcome> LostRaceOutcomeAsync(Guid characterId, long? editedVersion,
        CancellationToken cancellationToken)
    {
        if (editedVersion is not { } version)
        {
            return RosterOutcome.ConcurrentChange;
        }

        await using var query = sessions.QuerySession();
        return await query.LoadAsync<CharacterDocument>(characterId, cancellationToken) is { } current &&
               current.Version == version
            ? RosterOutcome.ConcurrentChange
            : RosterOutcome.StaleVersion;
    }

    private async Task<RosterOutcome> UniqueConflictOutcomeAsync(Guid characterId, CharacterDefinition? definition,
        CancellationToken cancellationToken)
    {
        await using (var inboxQuery = sessions.QuerySession())
        {
            if (definition is not null &&
                await inboxQuery.IsAnyInboxNameTakenAsync(characterId, definition.Inboxes, cancellationToken))
            {
                return RosterOutcome.InboxNameAlreadyUsed;
            }
        }

        var typedNames = definition?.NewStats.Select(stat => CatalogNames.Normalize(stat.Name)).ToArray() ?? [];
        if (typedNames.Length == 0)
        {
            return RosterOutcome.ConcurrentChange;
        }

        await using var query = sessions.QuerySession();
        return await query.Query<CharacterStatDocument>().AnyAsync(stat => typedNames.Contains(stat.NormalizedName),
            cancellationToken)
            ? RosterOutcome.NameAlreadyUsed
            : RosterOutcome.ConcurrentChange;
    }

    private static async Task<CharacterSummary> ToSummaryAsync(IQuerySession session, CharacterDocument character,
        CancellationToken cancellationToken) =>
        (await ToSummariesAsync(session, [character], cancellationToken))[0];

    private static async Task<IReadOnlyList<CharacterSummary>> ToSummariesAsync(
        IQuerySession session,
        CharacterDocument[] characters,
        CancellationToken cancellationToken)
    {
        if (characters.Length == 0)
        {
            return [];
        }

        var playerIds = characters.Select(character => character.PlayerId).Distinct().ToArray();
        var players = (await session.LoadManyAsync<PlayerDocument>(cancellationToken, playerIds))
            .ToDictionary(player => player.Id, player => player.DisplayName);
        var stats = (await session.Query<CharacterStatDocument>().ToListAsync(cancellationToken))
            .OrderBy(stat => stat.NormalizedName, StringComparer.Ordinal)
            .ToArray();
        var categoryIds = characters
            .SelectMany(character => new[] { character.Species?.EntryId, character.CharacterType?.EntryId })
            .OfType<Guid>()
            .Distinct()
            .ToArray();
        var categories = categoryIds.Length == 0
            ? new Dictionary<Guid, CharacterCategoryDocument>()
            : (await session.LoadManyAsync<CharacterCategoryDocument>(cancellationToken, categoryIds))
            .ToDictionary(entry => entry.Id);
        var inboxes = (await session.LoadInboxesAsync(characters.Select(character => character.Id).ToArray(),
                cancellationToken))
            .OrderBy(inbox => inbox.Name, StringComparer.Ordinal)
            .ToLookup(inbox => inbox.CharacterId);
        return characters
            .Select(character => character.ToSummary(players.GetValueOrDefault(character.PlayerId, string.Empty), stats,
                inboxes[character.Id], categories))
            .ToArray();
    }

    /// <param name="Default">The value of a character that has no value of its own for the stat.</param>
    private sealed record ResolvedStatValue(CharacterStatValue Value, CharacterStatType Type, CharacterStatValue Default);
}
