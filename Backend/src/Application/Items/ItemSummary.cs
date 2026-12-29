namespace SciFiLarpNetwork.Backend.Application.Items;

/// <param name="RecipeLevel">The level a character needs to make the item; 0 while it has no recipe.</param>
/// <param name="MakesEmptyDatapad">Whether a workbench product of the item prints as a new empty datapad (SPEC-72).</param>
/// <param name="ImageId">The item's current picture, or <see langword="null"/> when it has none.</param>
/// <param name="Components">The components in name order.</param>
public sealed record ItemSummary(
    Guid ItemId,
    string Name,
    Guid ItemTypeId,
    Guid RarityId,
    string? Description,
    string? Effect,
    int Cost,
    int? Charges,
    DateOnly? ExpiresOn,
    int RecipeLevel,
    bool MakesEmptyDatapad,
    Guid? ImageId,
    IReadOnlyList<ItemComponentSummary> Components,
    bool IsArchived,
    long Version);
