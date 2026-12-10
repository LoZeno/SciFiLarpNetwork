using Marten;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories.CharacterCategoryDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Skills.SkillDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.CharacterCategories;

internal static class CharacterCategoryMappings
{
    extension(IQuerySession session)
    {
        /// <summary>The list's entry with the normalized name, archived or not.</summary>
        public Task<CharacterCategoryDocument?> FindCategoryEntryAsync(
            CharacterCategoryList list,
            string normalizedName,
            CancellationToken cancellationToken) =>
            session.Query<CharacterCategoryDocument>()
                .Where(entry => entry.List == list && entry.NormalizedName == normalizedName)
                .FirstOrDefaultAsync(cancellationToken);
    }

    extension(CharacterCategoryDocument entry)
    {
        /// <param name="talents">At least the entry's baseline talent, when it has one.</param>
        /// <param name="skills">At least the entry's baseline skills.</param>
        public CharacterCategorySummary ToSummary(
            IReadOnlyDictionary<Guid, TalentDocument> talents,
            IReadOnlyDictionary<Guid, SkillDocument> skills)
        {
            var baseline = entry.BaselineTalentId is { } talentId ? talents.GetValueOrDefault(talentId) : null;
            return new CharacterCategorySummary(
                entry.Id,
                entry.List,
                entry.Name,
                entry.TalentLimit,
                entry.BaselineTalentId,
                baseline?.Name,
                baseline?.IsArchived ?? false,
                BaselineSkillsOf(entry, skills),
                entry.IsArchived,
                entry.Version);
        }
    }

    private static BaselineSkillSummary[] BaselineSkillsOf(
        CharacterCategoryDocument entry,
        IReadOnlyDictionary<Guid, SkillDocument> skills) =>
        [
            .. entry.BaselineSkills
                .Select(baseline => skills.TryGetValue(baseline.SkillId, out var skill)
                    ? new BaselineSkillSummary(
                        baseline.SkillId,
                        skill.Name,
                        baseline.Count,
                        skill.IsArchived,
                        skill.GameFlags.Contains(GameFlag.GivesExtraTalent))
                    : new BaselineSkillSummary(baseline.SkillId, string.Empty, baseline.Count, false, false))
                .OrderBy(summary => summary.Name, StringComparer.OrdinalIgnoreCase)
        ];

    extension(CharacterCategoryDocument entry)
    {
        /// <summary>The skill ids the entry gives as baseline skills.</summary>
        public IEnumerable<Guid> BaselineSkillIds => entry.BaselineSkills.Select(skill => skill.SkillId);
    }
}
