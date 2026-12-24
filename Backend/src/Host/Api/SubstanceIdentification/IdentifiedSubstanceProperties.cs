using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Api.SubstanceIdentification;

/// <param name="IsUsedUp">Whether the scanned card is deactivated.</param>
public sealed record IdentifiedSubstanceProperties(
    string Name,
    string TypeName,
    SubstanceRole Role,
    string? Description,
    string? Effect,
    SubstanceUseMode UseMode,
    int Efficacy,
    DateOnly? ExpiresOn,
    bool IsUsedUp);
