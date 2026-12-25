using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

/// <param name="Role">The role of the substance's type; it never changes.</param>
/// <param name="RecipeKey">The <see cref="SubstanceRecipes.Key"/> of the recipe; unique, so no two substances share one.</param>
/// <param name="RecipeLevel">The level a character needs to make the substance; 0 while it has no recipe.</param>
/// <param name="SearchText">The normalized name, description and effect, searched by the substance list.</param>
/// <param name="ImageId">The current picture, or <see langword="null"/> when the substance has none.</param>
public sealed record SubstanceDocument(
    Guid Id,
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
    string SearchText,
    Guid? ImageId,
    bool IsArchived)
{
    /// <summary>The substance stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
