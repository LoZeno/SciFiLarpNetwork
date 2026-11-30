using System.Globalization;

namespace SciFiLarpNetwork.Backend.Domain.Substances;

/// <summary>
/// Rules for a substance's recipe. Only ingredients go into recipes and ingredients have none, so a substance can never
/// contain itself. The order does not matter: two recipes are the same when they hold the same ingredients with the
/// same quantities.
/// </summary>
public static class SubstanceRecipes
{
    public const int MaximumQuantity = 99;

    public const int MaximumIngredients = 20;

    /// <summary>Whether substances of <paramref name="role"/> have a recipe: every role but ingredient.</summary>
    public static bool HasRecipe(SubstanceRole role) => role != SubstanceRole.Ingredient;

    /// <summary>Checks one recipe on its own, without looking at other substances.</summary>
    public static SubstanceRecipeProblem FindStructuralProblem(SubstanceRole role, IReadOnlyList<SubstanceIngredient> ingredients) =>
        ingredients.Count > 0 && !HasRecipe(role) ? SubstanceRecipeProblem.IngredientHasNoRecipe
        : ingredients.Any(ingredient => ingredient.Quantity is < 1 or > MaximumQuantity) ? SubstanceRecipeProblem.InvalidQuantity
        : ingredients.DistinctBy(ingredient => ingredient.SubstanceId).Count() != ingredients.Count
            ? SubstanceRecipeProblem.DuplicateIngredient
        : ingredients.Count > MaximumIngredients ? SubstanceRecipeProblem.TooManyIngredients
        : SubstanceRecipeProblem.None;

    /// <summary>
    /// The text two substances share exactly when their recipes are the same. A substance with an empty recipe gets a
    /// key of its own, because only non-empty recipes must be unique.
    /// </summary>
    public static string Key(Guid substanceId, IReadOnlyList<SubstanceIngredient> ingredients) =>
        ingredients.Count == 0
            ? $"none:{substanceId:N}"
            : string.Join(',', ingredients
                .OrderBy(ingredient => ingredient.SubstanceId)
                .Select(ingredient => string.Create(CultureInfo.InvariantCulture,
                    $"{ingredient.SubstanceId:N}x{ingredient.Quantity}")));
}
