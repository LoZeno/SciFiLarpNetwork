using Marten;
using SciFiLarpNetwork.Backend.Application.Players.Refusals;
using SciFiLarpNetwork.Backend.Domain.CharacterSkills;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories.CharacterCategoryDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Players;

/// <summary>Describes the skills and talents a refused change is about, with the prerequisites they miss.</summary>
internal static class CharacterSkillRefusal
{
    /// <summary>The entries of a finding, in name order; an entry that does not exist is named by its identifier.</summary>
    /// <param name="before">The stored state, which shows what the change removes.</param>
    /// <param name="requested">The refused state, which the prerequisites are checked against.</param>
    public static async Task<IReadOnlyList<AffectedEntry>> DescribeAsync(
        IQuerySession session,
        CharacterSkillCatalog catalog,
        CharacterSkillFinding finding,
        CharacterSkillState before,
        CharacterSkillState requested,
        CancellationToken cancellationToken)
    {
        var skills = finding.SkillIds.ToDictionary(
            skillId => skillId,
            skillId => MissedBySkill(catalog, finding.Problem, before, requested, skillId));
        var talents = finding.TalentIds.ToDictionary(
            talentId => talentId,
            talentId => MissedByTalent(catalog, finding.Problem, before, requested, talentId));
        var names = await LoadNamesAsync(session, skills, talents, cancellationToken);
        return
        [
            .. skills.Select(entry => Describe(RefusalEntryKind.Skill, entry.Key, entry.Value, names))
                .Concat(talents.Select(entry => Describe(RefusalEntryKind.Talent, entry.Key, entry.Value, names)))
                .OrderBy(entry => entry.Name, StringComparer.CurrentCulture)
        ];
    }

    /// <summary>
    /// A refused removal lists only the prerequisites it breaks: the character may keep a skill whose other
    /// prerequisites were added to the catalog later.
    /// </summary>
    private static UnmetGroup[] MissedBySkill(
        CharacterSkillCatalog catalog,
        CharacterSkillProblem problem,
        CharacterSkillState before,
        CharacterSkillState requested,
        Guid skillId) =>
        problem switch
        {
            CharacterSkillProblem.PrerequisitesNotMet =>
                GroupsOf(RefusalEntryKind.Skill, PrerequisiteGroups.Unmet(
                    catalog.Skills[skillId].PrerequisiteGroups, requested.OwnedSkillIds)),
            CharacterSkillProblem.RequiredByOtherSkills =>
                GroupsOf(RefusalEntryKind.Skill, PrerequisiteGroups.BrokenByRemoving(
                    catalog.Skills[skillId].PrerequisiteGroups, before.SkillIdsLostIn(requested), requested.OwnedSkillIds)),
            _ => []
        };

    /// <summary>As for skills, a refused removal lists only the talents whose removal breaks a prerequisite.</summary>
    private static UnmetGroup[] MissedByTalent(
        CharacterSkillCatalog catalog,
        CharacterSkillProblem problem,
        CharacterSkillState before,
        CharacterSkillState requested,
        Guid talentId) =>
        problem switch
        {
            CharacterSkillProblem.TalentPrerequisitesNotMet or CharacterSkillProblem.TalentPrerequisitesLost =>
                UnmetOfTalent(catalog, requested, talentId),
            CharacterSkillProblem.RequiredByOtherTalents =>
                GroupsOf(RefusalEntryKind.Talent, PrerequisiteGroups.BrokenByRemoving(
                    catalog.Talents[talentId].PrerequisiteGroups, before.TalentIdsLostIn(requested), requested.OwnedTalentIds)),
            _ => []
        };

    private static UnmetGroup[] GroupsOf(RefusalEntryKind kind, IReadOnlyList<IReadOnlyList<Guid>> groups) =>
        [.. groups.Select(group => new UnmetGroup(kind, group))];

    private static UnmetGroup[] UnmetOfTalent(CharacterSkillCatalog catalog, CharacterSkillState requested, Guid talentId)
    {
        var talent = catalog.Talents[talentId];
        var unmet = new TalentPrerequisites(talent.SpeciesIds, talent.CharacterTypeIds, talent.PrerequisiteGroups)
            .UnmetBy(requested.SpeciesId, requested.CharacterTypeId, requested.OwnedTalentIds);
        return
        [
            .. new[]
            {
                new UnmetGroup(RefusalEntryKind.Species, unmet.SpeciesIds),
                new UnmetGroup(RefusalEntryKind.CharacterType, unmet.CharacterTypeIds)
            }.Where(group => group.EntryIds.Count > 0),
            .. GroupsOf(RefusalEntryKind.Talent, unmet.TalentGroups)
        ];
    }

    private static async Task<Dictionary<Guid, string>> LoadNamesAsync(
        IQuerySession session,
        Dictionary<Guid, UnmetGroup[]> skills,
        Dictionary<Guid, UnmetGroup[]> talents,
        CancellationToken cancellationToken)
    {
        var groups = skills.Values.Concat(talents.Values).SelectMany(unmet => unmet).ToArray();
        var skillNames = await NamesAsync<SkillDocument>(session,
            [.. skills.Keys, .. IdsOf(groups, RefusalEntryKind.Skill)], skill => (skill.Id, skill.Name), cancellationToken);
        var talentNames = await NamesAsync<TalentDocument>(session,
            [.. talents.Keys, .. IdsOf(groups, RefusalEntryKind.Talent)], talent => (talent.Id, talent.Name), cancellationToken);
        var categoryNames = await NamesAsync<CharacterCategoryDocument>(session,
            [.. IdsOf(groups, RefusalEntryKind.Species), .. IdsOf(groups, RefusalEntryKind.CharacterType)],
            entry => (entry.Id, entry.Name), cancellationToken);
        return skillNames.Concat(talentNames).Concat(categoryNames).ToDictionary(entry => entry.Id, entry => entry.Name);
    }

    private static async Task<IEnumerable<(Guid Id, string Name)>> NamesAsync<T>(
        IQuerySession session,
        Guid[] ids,
        Func<T, (Guid Id, string Name)> nameOf,
        CancellationToken cancellationToken)
        where T : notnull =>
        ids.Length == 0
            ? []
            : (await session.LoadManyAsync<T>(cancellationToken, ids.Distinct().ToArray())).Select(nameOf);

    private static IEnumerable<Guid> IdsOf(UnmetGroup[] groups, RefusalEntryKind kind) =>
        groups.Where(group => group.Kind == kind).SelectMany(group => group.EntryIds);

    private static AffectedEntry Describe(
        RefusalEntryKind kind,
        Guid entryId,
        UnmetGroup[] unmet,
        Dictionary<Guid, string> names) =>
        new(kind, entryId, NameOf(entryId, names),
        [
            .. unmet.Select(group => new UnmetRequirement(group.Kind,
                [.. group.EntryIds.Select(id => NameOf(id, names)).Order(StringComparer.CurrentCulture)]))
        ]);

    private static string NameOf(Guid entryId, Dictionary<Guid, string> names) =>
        names.TryGetValue(entryId, out var name) ? name : entryId.ToString("D");
}
