namespace SciFiLarpNetwork.Management.Api.Substances;

/// <param name="Role">The role of the substance's type, for example <c>ingredient</c>.</param>
/// <param name="UseMode">The use mode, for example <c>contact</c>.</param>
internal sealed record SubstanceProperties(
    Guid SubstanceId,
    string Name,
    Guid SubstanceTypeId,
    string Role,
    Guid RarityId,
    string? Description,
    string? Effect,
    int Cost,
    DateOnly? ExpiresOn,
    string UseMode,
    int Efficacy,
    int RecipeLevel,
    Guid? ImageId,
    IReadOnlyList<SubstanceIngredientProperties> Ingredients,
    bool IsArchived,
    long Version)
{
    /// <summary>The role whose substances are building blocks and have no recipe.</summary>
    public const string IngredientRole = "ingredient";

    public bool HasRecipe => Role != IngredientRole;
}
