using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>The details of a substance an administrator types; the recipe and the image are changed separately.</summary>
/// <param name="RecipeLevel">The level a character needs to make the substance; stored as 0 while it has no recipe.</param>
public sealed record SubstanceDefinition(
    string Name,
    Guid SubstanceTypeId,
    Guid RarityId,
    string? Description,
    string? Effect,
    int Cost,
    DateOnly? ExpiresOn,
    SubstanceUseMode UseMode,
    int Efficacy,
    int RecipeLevel = 0);
