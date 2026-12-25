using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Domain.Events.SubstanceEvents;

/// <param name="Role">The role of the substance's type. It never changes: a later type change keeps the role.</param>
/// <param name="RecipeKey">The <see cref="SubstanceRecipes.Key"/> of <paramref name="Ingredients"/>.</param>
/// <param name="RecipeLevel">The level a character needs to make the substance; 0 while it has no recipe.</param>
/// <param name="ClonedFromSubstanceId">The substance this one was cloned from, if any.</param>
public sealed record SubstanceCreated(
    Guid SubstanceId,
    string Name,
    string NormalizedName,
    Guid SubstanceTypeId,
    SubstanceRole Role,
    Guid RarityId,
    string? Description,
    string? Effect,
    int Cost,
    DateOnly? ExpiresOn,
    SubstanceUseMode UseMode,
    int Efficacy,
    SubstanceIngredient[] Ingredients,
    string RecipeKey,
    int RecipeLevel,
    Guid? ClonedFromSubstanceId,
    DateTimeOffset OccurredAtUtc);
