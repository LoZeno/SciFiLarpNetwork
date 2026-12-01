namespace SciFiLarpNetwork.Backend.Domain.Substances;

public enum SubstanceRecipeProblem
{
    None,
    IngredientHasNoRecipe,
    InvalidQuantity,
    TooManyIngredients,
    DuplicateIngredient
}
