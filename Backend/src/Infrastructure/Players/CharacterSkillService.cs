using Marten;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Application.Players.Refusals;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Characters;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

/// <summary>
/// Saving follows Marten's command handler workflow: <c>FetchForWriting</c> on the character stream at the edited
/// version, then one <c>SaveChangesAsync</c>. Talent, skill, species, and character-type streams are only read. A
/// catalog change committed at the same moment (a skill archived, its cost or prerequisites changed, a talent limit
/// lowered) leaves the character in a state the specification allows for catalog changes made after a pick, so those
/// streams are not locked. Experience points, species, and character type live on the character stream, so changing
/// them conflicts with this command.
/// </summary>
internal sealed class CharacterSkillService(AttributedSessionFactory sessions, TimeProvider timeProvider)
    : ICharacterSkillService
{
    public async Task<CharacterSkillsSummary?> GetCharacterSkillsAsync(Guid characterId,
        CancellationToken cancellationToken = default)
    {
        await using var session = sessions.QuerySession();
        if (await session.LoadAsync<CharacterDocument>(characterId, cancellationToken) is not { } character)
        {
            return null;
        }

        var state = CharacterSkillCatalog.StateOf(character);
        return ToSummary(character, await CharacterSkillCatalog.LoadAsync(session, [state], cancellationToken));
    }

    public async Task<CharacterSkillsResult> SaveCharacterSkillsAsync(
        Guid characterId,
        long expectedVersion,
        CharacterSkillsDefinition definition,
        CancellationToken cancellationToken = default)
    {
        if (CharacterSkillsDefinitionValidator.Validate(definition) is { } invalid)
        {
            return Failure(invalid);
        }

        await using var session = sessions.OpenSession();
        var (fetchOutcome, stream) =
            await session.FetchExpectedAsync<CharacterDocument>(characterId, expectedVersion, cancellationToken);
        if (stream?.Aggregate is not { } current)
        {
            return Failure(fetchOutcome);
        }

        var before = CharacterSkillCatalog.StateOf(current);
        var requested = before with
        {
            TalentIds = InPickOrder(before.TalentIds, definition.TalentIds),
            Purchases = definition.Purchases
                .Select(purchase => purchase with { Specifics = CharacterTexts.Normalize(purchase.Specifics) })
                .ToArray()
        };
        var catalog = await CharacterSkillCatalog.LoadAsync(session, [before, requested], cancellationToken);
        var (species, characterType) = definition.UpdateBaselines
            ? (catalog.CurrentPickOf(current.Species?.EntryId), catalog.CurrentPickOf(current.CharacterType?.EntryId))
            : (current.Species, current.CharacterType);
        requested = CharacterSkillCatalog.WithBaselinesOf(requested, species, characterType);
        var finding = catalog.Check(current.ExperiencePoints, before, requested);
        if (finding.Problem != CharacterSkillProblem.None)
        {
            return Failure(CharacterSkillOutcomes.ToOutcome(finding.Problem),
                await CharacterSkillRefusal.DescribeAsync(session, catalog, finding, before, requested, cancellationToken));
        }

        var now = timeProvider.GetUtcNow();
        var skillsChanged = !requested.TalentIds.SequenceEqual(before.TalentIds) ||
                            !requested.Purchases.SequenceEqual(before.Purchases);
        var baselineChanged = species != current.Species || characterType != current.CharacterType;
        if (!skillsChanged && !baselineChanged)
        {
            return Success(ToSummary(current, catalog));
        }

        if (skillsChanged)
        {
            stream.AppendOne(new CharacterSkillsChanged(characterId, [.. requested.TalentIds], [.. requested.Purchases], now));
        }

        if (baselineChanged)
        {
            stream.AppendOne(new CharacterBaselinesUpdated(characterId, characterType?.BaselineTalentId,
                [.. species?.BaselineSkills ?? []], now));
        }

        // Only the character stream is appended to, so a rejected commit means the character itself moved on.
        var outcome = await session.CommitAsync(
            () => Task.FromResult(RosterOutcome.StaleVersion),
            RosterWrites.ConcurrentChange,
            cancellationToken);
        if (outcome != RosterOutcome.Succeeded)
        {
            return Failure(outcome);
        }

        var saved = await session.LoadAsync<CharacterDocument>(characterId, cancellationToken);
        return Success(ToSummary(saved!, catalog));
    }

    /// <summary>
    /// Talents stay in the order they were picked: kept talents keep their stored place and new ones follow in the
    /// requested order, so a client listing talents in another order (baseline talents first) changes nothing.
    /// </summary>
    private static Guid[] InPickOrder(IReadOnlyList<Guid> stored, IReadOnlyList<Guid> requested) =>
        [.. stored.Where(requested.Contains), .. requested.Where(talentId => !stored.Contains(talentId))];

    private static CharacterSkillsResult Success(CharacterSkillsSummary summary) =>
        new(RosterOutcome.Succeeded, summary, []);

    private static CharacterSkillsResult Failure(RosterOutcome outcome, IReadOnlyList<AffectedEntry>? affected = null) =>
        new(outcome, null, affected ?? []);

    /// <param name="catalog">Loaded for at least the character's stored state.</param>
    private static CharacterSkillsSummary ToSummary(CharacterDocument character, CharacterSkillCatalog catalog)
    {
        var state = CharacterSkillCatalog.StateOf(character);
        return new CharacterSkillsSummary(
            character.Id,
            character.Name,
            character.ExperiencePoints,
            CharacterSkillRules.FreePoints(character.ExperiencePoints, character.SkillPurchases,
                skillId => catalog.Skills[skillId].Cost),
            catalog.TalentLimitOf(state),
            catalog.ExtraTalentsOf(state),
            state.CountedTalentIds.Count,
            state.BaselineTalentIds.Concat(state.TalentIds)
                .Distinct()
                .Select(talentId => catalog.Talents[talentId])
                .Select(talent => new CharacterTalentSummary(talent.Id, talent.Name, talent.IsArchived,
                    state.TalentIds.Contains(talent.Id), state.BaselineTalentIds.Contains(talent.Id)))
                .ToArray(),
            new[]
                {
                    BaselineOf(CharacterCategoryList.Species, character.Species, catalog),
                    BaselineOf(CharacterCategoryList.CharacterType, character.CharacterType, catalog)
                }
                .OfType<CharacterBaselineSummary>()
                .ToArray(),
            SkillsOf(state.BaselineSkills, catalog),
            character.SkillPurchases
                .Select(purchase => (Purchase: purchase, Skill: catalog.Skills[purchase.SkillId]))
                .OrderBy(owned => owned.Skill.NormalizedName, StringComparer.Ordinal)
                .Select(owned => new CharacterSkillPurchaseSummary(
                    owned.Skill.Id,
                    owned.Skill.Name,
                    owned.Purchase.TalentId,
                    owned.Purchase.Count,
                    owned.Purchase.Specifics,
                    owned.Skill.Cost,
                    owned.Skill.IsMultiPurchase,
                    owned.Skill.IsArchived,
                    owned.Skill.GameFlags.Contains(GameFlag.GivesExtraTalent)))
                .ToArray(),
            state.SpeciesId,
            state.CharacterTypeId,
            character.Version);
    }

    /// <summary>No row when the entry gives no baselines, now or when they were stored.</summary>
    private static CharacterBaselineSummary? BaselineOf(
        CharacterCategoryList list,
        CharacterCategoryPick? pick,
        CharacterSkillCatalog catalog)
    {
        if (pick is null || !catalog.Categories.TryGetValue(pick.EntryId, out var entry) ||
            pick.BaselineTalentId is null && entry.BaselineTalentId is null &&
            pick.BaselineSkills.Count == 0 && entry.BaselineSkills.Length == 0)
        {
            return null;
        }

        return new CharacterBaselineSummary(
            list,
            entry.Name,
            pick.BaselineTalentId,
            NameOf(pick.BaselineTalentId, catalog),
            entry.BaselineTalentId,
            NameOf(entry.BaselineTalentId, catalog),
            SkillsOf(pick.BaselineSkills, catalog),
            SkillsOf(entry.BaselineSkills, catalog));
    }

    /// <param name="catalog">Loaded for at least the given skills.</param>
    private static BaselineSkillSummary[] SkillsOf(IReadOnlyList<BaselineSkill> skills, CharacterSkillCatalog catalog) =>
        [
            .. skills
                .Select(baseline => (Baseline: baseline, Skill: catalog.Skills[baseline.SkillId]))
                .OrderBy(owned => owned.Skill.NormalizedName, StringComparer.Ordinal)
                .Select(owned => new BaselineSkillSummary(
                    owned.Skill.Id,
                    owned.Skill.Name,
                    owned.Baseline.Count,
                    owned.Skill.IsArchived,
                    owned.Skill.GameFlags.Contains(GameFlag.GivesExtraTalent)))
        ];

    private static string? NameOf(Guid? talentId, CharacterSkillCatalog catalog) =>
        talentId is { } id && catalog.Talents.TryGetValue(id, out var talent) ? talent.Name : null;
}
