using Marten;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.Skills;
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
    /// <summary>Loads every talent, skill, and category entry the states refer to, including the entries' current baseline talents.</summary>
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
        var skillKeys = states.SelectMany(state => state.Purchases).Select(purchase => purchase.SkillId).Distinct().ToArray();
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
        new(
            character.TalentIds,
            BaselineTalentsOf(character.Species, character.CharacterType),
            character.SkillPurchases,
            character.Species?.EntryId,
            character.CharacterType?.EntryId);

    public static IReadOnlyList<Guid> BaselineTalentsOf(CharacterCategoryPick? species, CharacterCategoryPick? characterType) =>
        new[] { species?.BaselineTalentId, characterType?.BaselineTalentId }.OfType<Guid>().Distinct().ToArray();

    /// <summary>The talent limit before extra talents: the character type's, otherwise the species', otherwise none.</summary>
    public int? TalentLimitOf(CharacterSkillState state) =>
        TalentLimits.Of(LimitOf(state.CharacterTypeId), LimitOf(state.SpeciesId));

    public int ExtraTalentsOf(CharacterSkillState state) =>
        CharacterSkillRules.ExtraTalents(state.Purchases, GivesExtraTalent);

    /// <summary>The entry's current baseline talent, which a character gets when it picks or updates the entry.</summary>
    public CharacterCategoryPick? CurrentPickOf(Guid? entryId) =>
        entryId is { } id && Categories.TryGetValue(id, out var entry)
            ? new CharacterCategoryPick(entry.Id, entry.BaselineTalentId)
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

    private int? LimitOf(Guid? entryId) =>
        entryId is { } id && Categories.TryGetValue(id, out var entry) ? entry.TalentLimit : null;

    private bool GivesExtraTalent(Guid skillId) =>
        Skills.TryGetValue(skillId, out var skill) && skill.GameFlags.Contains(GameFlag.GivesExtraTalent);

    private static TalentFacts ToFacts(TalentDocument talent) =>
        new(talent.Id, talent.IsArchived,
            new TalentPrerequisites(talent.SpeciesIds, talent.CharacterTypeIds, talent.PrerequisiteGroups));

    private static SkillFacts ToFacts(SkillDocument skill) =>
        new(skill.Id, skill.Cost, skill.IsMultiPurchase, skill.IsArchived, skill.TalentIds, skill.PrerequisiteGroups,
            skill.GameFlags.Contains(GameFlag.GivesExtraTalent));
}
