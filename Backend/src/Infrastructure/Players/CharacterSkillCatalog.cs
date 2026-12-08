using Marten;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories.CharacterCategoryDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

/// <summary>
/// The catalog data the character skill rules need for one character: its talents, skills, species, and character
/// type, before and after a change. Shared by the character and character skill services.
/// </summary>
internal sealed record CharacterSkillCatalog(
    IReadOnlyDictionary<Guid, TalentDocument> Talents,
    IReadOnlyDictionary<Guid, SkillDocument> Skills,
    IReadOnlyDictionary<Guid, CharacterCategoryDocument> Categories)
{
    /// <summary>Loads every talent, skill, and category entry the states refer to, including the entries' current
    /// baseline talents and skills.</summary>
    public static async Task<CharacterSkillCatalog> LoadAsync(
        IQuerySession session,
        IReadOnlyList<CharacterSkillState> states,
        CancellationToken cancellationToken)
    {
        var categoryKeys = states
            .SelectMany(state => new[] { state.SpeciesId, state.CharacterTypeId })
            .OfType<Guid>()
            .Distinct()
            .ToArray();
        var categories = categoryKeys.Length == 0
            ? []
            : await session.LoadManyAsync<CharacterCategoryDocument>(cancellationToken, categoryKeys);
        var talentKeys = states
            .SelectMany(state => state.TalentIds.Concat(state.BaselineTalentIds))
            .Concat(categories.Select(entry => entry.BaselineTalentId).OfType<Guid>())
            .Distinct()
            .ToArray();
        var skillKeys = states
            .SelectMany(state => state.OwnedSkillIds)
            .Concat(categories.SelectMany(entry => entry.BaselineSkillIds))
            .Distinct()
            .ToArray();
        var talents = talentKeys.Length == 0
            ? []
            : await session.LoadManyAsync<TalentDocument>(cancellationToken, talentKeys);
        var skills = skillKeys.Length == 0
            ? []
            : await session.LoadManyAsync<SkillDocument>(cancellationToken, skillKeys);
        return new CharacterSkillCatalog(
            talents.ToDictionary(talent => talent.Id),
            skills.ToDictionary(skill => skill.Id),
            categories.ToDictionary(entry => entry.Id));
    }

    public static CharacterSkillState StateOf(CharacterDocument character) =>
        WithBaselinesOf(
            new CharacterSkillState(
                character.TalentIds,
                [],
                character.SkillPurchases,
                [],
                character.Species?.EntryId,
                character.CharacterType?.EntryId),
            character.Species,
            character.CharacterType);

    /// <summary>The state with the baseline talent of the character type pick and the baseline skills of the species
    /// pick.</summary>
    public static CharacterSkillState WithBaselinesOf(
        CharacterSkillState state,
        CharacterCategoryPick? species,
        CharacterCategoryPick? characterType) =>
        state with
        {
            BaselineTalentIds = characterType?.BaselineTalentId is { } talentId ? [talentId] : [],
            BaselineSkills = species?.BaselineSkills ?? []
        };

    /// <summary>The talent limit before extra talents: the character type's, otherwise none.</summary>
    public int? TalentLimitOf(CharacterSkillState state) =>
        state.CharacterTypeId is { } id && Categories.TryGetValue(id, out var entry) ? entry.TalentLimit : null;

    public int ExtraTalentsOf(CharacterSkillState state) =>
        CharacterSkillRules.ExtraTalents(state, GivesExtraTalent);

    /// <summary>The entry's current baselines, which a character gets when it picks the entry or updates its
    /// baselines.</summary>
    public CharacterCategoryPick? CurrentPickOf(Guid? entryId) =>
        entryId is { } id && Categories.TryGetValue(id, out var entry)
            ? new CharacterCategoryPick(entry.Id, entry.BaselineTalentId, entry.BaselineSkills)
            : null;

    public CharacterSkillFinding Check(int experiencePoints, CharacterSkillState current, CharacterSkillState requested) =>
        CharacterSkillRules.Check(new CharacterSkillChange(
            experiencePoints,
            TalentLimitOf(requested),
            current,
            requested,
            Talents.Values.ToDictionary(talent => talent.Id, ToFacts),
            Skills.Values.ToDictionary(skill => skill.Id, ToFacts)));

    /// <summary>The names a finding is about, in name order; a talent or skill that does not exist is named by its identifier.</summary>
    public IReadOnlyList<string> NamesOf(CharacterSkillFinding finding) =>
        finding.SkillIds.Select(skillId => Skills.TryGetValue(skillId, out var skill) ? skill.Name : skillId.ToString("D"))
            .Concat(finding.TalentIds.Select(talentId =>
                Talents.TryGetValue(talentId, out var talent) ? talent.Name : talentId.ToString("D")))
            .Order(StringComparer.CurrentCulture)
            .ToArray();

    private bool GivesExtraTalent(Guid skillId) =>
        Skills.TryGetValue(skillId, out var skill) && skill.GameFlags.Contains(GameFlag.GivesExtraTalent);

    private static TalentFacts ToFacts(TalentDocument talent) =>
        new(talent.Id, talent.IsArchived,
            new TalentPrerequisites(talent.SpeciesIds, talent.CharacterTypeIds, talent.PrerequisiteGroups));

    private static SkillFacts ToFacts(SkillDocument skill) =>
        new(skill.Id, skill.Cost, skill.IsMultiPurchase, skill.IsArchived, skill.TalentIds, skill.PrerequisiteGroups,
            skill.GameFlags.Contains(GameFlag.GivesExtraTalent));
}
