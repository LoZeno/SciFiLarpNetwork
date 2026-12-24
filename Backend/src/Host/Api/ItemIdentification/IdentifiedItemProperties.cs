namespace SciFiLarpNetwork.Backend.Api.ItemIdentification;

/// <param name="IsUsedUp">Whether the scanned card is deactivated.</param>
public sealed record IdentifiedItemProperties(
    string Name,
    string TypeName,
    string? Description,
    string? Effect,
    int? Charges,
    DateOnly? ExpiresOn,
    bool IsUsedUp);
