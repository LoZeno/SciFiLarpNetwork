namespace SciFiLarpNetwork.Backend.Application.Items;

/// <summary>The details of an item an administrator types; components and the image are changed separately.</summary>
/// <param name="RecipeLevel">The level a character needs to make the item; stored as 0 while it has no components.</param>
/// <param name="MakesEmptyDatapad">Whether a workbench product of the item prints as a new empty datapad (SPEC-72); stored as
/// <see langword="false"/> while it has no components.</param>
public sealed record ItemDefinition(
    string Name,
    Guid ItemTypeId,
    Guid RarityId,
    string? Description,
    string? Effect,
    int Cost,
    int? Charges,
    DateOnly? ExpiresOn,
    int RecipeLevel = 0,
    bool MakesEmptyDatapad = false);
