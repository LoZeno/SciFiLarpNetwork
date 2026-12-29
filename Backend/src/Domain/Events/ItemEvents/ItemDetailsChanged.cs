namespace SciFiLarpNetwork.Backend.Domain.Events.ItemEvents;

/// <summary>Records every new detail of an edit in one event; components and the image have events of their own.</summary>
/// <param name="RecipeLevel">The level a character needs to make the item; 0 while it has no recipe.</param>
/// <param name="MakesEmptyDatapad">Whether a workbench product of the item prints as a new empty datapad (SPEC-72).</param>
public sealed record ItemDetailsChanged(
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
    int RecipeLevel,
    bool MakesEmptyDatapad,
    DateTimeOffset OccurredAtUtc);
