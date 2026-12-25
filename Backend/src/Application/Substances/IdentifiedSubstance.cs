using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>
/// What a player may know of a substance. Cost, rarity, recipe and copies are left out: they are administrator data, and
/// the recipe is the workbench's secret.
/// </summary>
/// <param name="IsUsedUp">Whether the scanned card is deactivated.</param>
public sealed record IdentifiedSubstance(
    string Name,
    string TypeName,
    SubstanceRole Role,
    string? Description,
    string? Effect,
    SubstanceUseMode UseMode,
    int Efficacy,
    DateOnly? ExpiresOn,
    Guid? ImageId,
    bool IsUsedUp);
