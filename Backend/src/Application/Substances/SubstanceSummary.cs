using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <param name="Role">The role of the substance's type.</param>
/// <param name="RecipeLevel">The level a character needs to make the substance; 0 while it has no recipe.</param>
/// <param name="ImageId">The substance's current picture, or <see langword="null"/> when it has none.</param>
/// <param name="Ingredients">The recipe in name order; always empty for an ingredient.</param>
public sealed record SubstanceSummary(
    Guid SubstanceId,
    string Name,
    Guid SubstanceTypeId,
    SubstanceRole Role,
    Guid RarityId,
    string? Description,
    string? Effect,
    int Cost,
    DateOnly? ExpiresOn,
    SubstanceUseMode UseMode,
    int Efficacy,
    int RecipeLevel,
    Guid? ImageId,
    IReadOnlyList<SubstanceIngredientSummary> Ingredients,
    bool IsArchived,
    long Version);
