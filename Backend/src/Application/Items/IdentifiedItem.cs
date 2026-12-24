namespace SciFiLarpNetwork.Backend.Application.Items;

/// <summary>
/// What a player may know of an item. Cost, rarity, components and copies are left out: they are administrator data, and
/// the components are the technical workbench's secret.
/// </summary>
/// <param name="IsUsedUp">Whether the scanned card is deactivated.</param>
public sealed record IdentifiedItem(
    string Name,
    string TypeName,
    string? Description,
    string? Effect,
    int? Charges,
    DateOnly? ExpiresOn,
    Guid? ImageId,
    bool IsUsedUp);
