using SciFiLarpNetwork.Backend.Application.Items;

namespace SciFiLarpNetwork.Backend.Api.ItemIdentification;

/// <param name="IsUsedUp">Whether the scanned card is deactivated.</param>
public sealed record IdentifiedItemProperties(
    string Name,
    string TypeName,
    string? Description,
    string? Effect,
    int? Charges,
    DateOnly? ExpiresOn,
    bool IsUsedUp)
{
    public static IdentifiedItemProperties Of(IdentifiedItem item) =>
        new(item.Name, item.TypeName, item.Description, item.Effect, item.Charges, item.ExpiresOn, item.IsUsedUp);
}
