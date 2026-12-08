using Marten;
using SciFiLarpNetwork.Backend.Application.CharacterCategories;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;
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
        public CharacterCategorySummary ToSummary(IReadOnlyDictionary<Guid, TalentDocument> talents)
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
                entry.IsArchived,
                entry.Version);
        }
    }
}
