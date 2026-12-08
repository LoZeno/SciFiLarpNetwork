using SciFiLarpNetwork.Backend.Application.Skills;
using SciFiLarpNetwork.Backend.Domain.CharacterCategories;

namespace SciFiLarpNetwork.Backend.Application.CharacterCategories;

/// <summary>
/// The species and character-type lists. Both follow the same rules; every method works on the given list only.
/// </summary>
public interface ICharacterCategoryService
{
    /// <summary>The list's entries, in name order.</summary>
    Task<IReadOnlyList<CharacterCategorySummary>> GetEntriesAsync(
        CharacterCategoryList list,
        bool includeArchived,
        CancellationToken cancellationToken = default);

    Task<CharacterCategorySummary?> GetEntryAsync(
        CharacterCategoryList list,
        Guid entryId,
        CancellationToken cancellationToken = default);

    Task<CatalogResult<CharacterCategorySummary>> CreateEntryAsync(
        CharacterCategoryList list,
        CharacterCategoryDefinition definition,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Replaces the entry's name, talent limit, and baseline talent if it is still at <paramref name="expectedVersion"/>;
    /// otherwise reports <see cref="CatalogOutcome.StaleVersion"/>. Characters keep their stored baseline talents.
    /// </summary>
    Task<CatalogResult<CharacterCategorySummary>> UpdateEntryAsync(
        CharacterCategoryList list,
        Guid entryId,
        long expectedVersion,
        CharacterCategoryDefinition definition,
        CancellationToken cancellationToken = default);

    Task<CatalogResult<CharacterCategorySummary>> ArchiveEntryAsync(
        CharacterCategoryList list,
        Guid entryId,
        CancellationToken cancellationToken = default);

    Task<CatalogResult<CharacterCategorySummary>> UnarchiveEntryAsync(
        CharacterCategoryList list,
        Guid entryId,
        CancellationToken cancellationToken = default);
}
