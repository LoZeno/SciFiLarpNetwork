using SciFiLarpNetwork.Backend.Domain.Items;

namespace SciFiLarpNetwork.Backend.Domain.Events.ItemEvents;

/// <param name="RecipeKey">The <see cref="ItemRecipes.Key"/> of <paramref name="Components"/>.</param>
/// <param name="RecipeLevel">The level a character needs to make the item; 0 while it has no recipe.</param>
/// <param name="MakesEmptyDatapad">Whether a workbench product of the item prints as a new empty datapad (SPEC-72).</param>
/// <param name="ClonedFromItemId">The item this one was cloned from, if any.</param>
public sealed record ItemCreated(
    Guid ItemId,
    string Name,
    string NormalizedName,
    Guid ItemTypeId,
    Guid RarityId,
    string? Description,
    string? Effect,
    int Cost,
    int? Charges,
    DateOnly? ExpiresOn,
    ItemComponent[] Components,
    string RecipeKey,
    int RecipeLevel,
    bool MakesEmptyDatapad,
    Guid? ClonedFromItemId,
    DateTimeOffset OccurredAtUtc);
