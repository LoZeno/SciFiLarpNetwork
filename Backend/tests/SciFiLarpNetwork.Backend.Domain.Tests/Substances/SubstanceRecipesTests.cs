using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Substances;

public sealed class SubstanceRecipesTests
{
    private static readonly Guid Medicine = Guid.NewGuid();
    private static readonly Guid Salt = Guid.NewGuid();
    private static readonly Guid Herb = Guid.NewGuid();

    [Fact]
    public void ValidRecipeHasNoProblem()
    {
        Assert.Equal(SubstanceRecipeProblem.None,
            SubstanceRecipes.FindStructuralProblem(SubstanceRole.Medicine, [new(Salt, 2), new(Herb, 1)]));
    }

    [Theory]
    [InlineData(SubstanceRole.Ingredient)]
    [InlineData(SubstanceRole.Medicine)]
    [InlineData(SubstanceRole.Toxin)]
    [InlineData(SubstanceRole.Drug)]
    public void EmptyRecipeHasNoProblem(SubstanceRole role)
    {
        Assert.Equal(SubstanceRecipeProblem.None, SubstanceRecipes.FindStructuralProblem(role, []));
    }

    [Fact]
    public void IngredientCannotHaveARecipe()
    {
        Assert.Equal(SubstanceRecipeProblem.IngredientHasNoRecipe,
            SubstanceRecipes.FindStructuralProblem(SubstanceRole.Ingredient, [new(Salt, 1)]));
    }

    [Theory]
    [InlineData(SubstanceRole.Ingredient, false)]
    [InlineData(SubstanceRole.Medicine, true)]
    [InlineData(SubstanceRole.Toxin, true)]
    [InlineData(SubstanceRole.Drug, true)]
    public void EveryRoleButIngredientHasARecipe(SubstanceRole role, bool hasRecipe)
    {
        Assert.Equal(hasRecipe, SubstanceRecipes.HasRecipe(role));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(SubstanceRecipes.MaximumQuantity + 1)]
    public void QuantityOutsideTheRangeIsInvalid(int quantity)
    {
        Assert.Equal(SubstanceRecipeProblem.InvalidQuantity,
            SubstanceRecipes.FindStructuralProblem(SubstanceRole.Toxin, [new(Salt, quantity)]));
    }

    [Fact]
    public void MaximumQuantityIsValid()
    {
        Assert.Equal(SubstanceRecipeProblem.None,
            SubstanceRecipes.FindStructuralProblem(SubstanceRole.Toxin, [new(Salt, SubstanceRecipes.MaximumQuantity)]));
    }

    [Fact]
    public void SameIngredientTwiceIsADuplicate()
    {
        Assert.Equal(SubstanceRecipeProblem.DuplicateIngredient,
            SubstanceRecipes.FindStructuralProblem(SubstanceRole.Drug, [new(Salt, 1), new(Salt, 2)]));
    }

    [Fact]
    public void MoreThanTheMaximumIngredientsIsTooMany()
    {
        SubstanceIngredient[] ingredients =
            [.. Enumerable.Range(0, SubstanceRecipes.MaximumIngredients + 1).Select(_ => new SubstanceIngredient(Guid.NewGuid(), 1))];

        Assert.Equal(SubstanceRecipeProblem.TooManyIngredients, SubstanceRecipes.FindStructuralProblem(SubstanceRole.Drug, ingredients));
    }

    [Fact]
    public void MaximumIngredientsAreAllowed()
    {
        SubstanceIngredient[] ingredients =
            [.. Enumerable.Range(0, SubstanceRecipes.MaximumIngredients).Select(_ => new SubstanceIngredient(Guid.NewGuid(), 1))];

        Assert.Equal(SubstanceRecipeProblem.None, SubstanceRecipes.FindStructuralProblem(SubstanceRole.Drug, ingredients));
    }

    [Fact]
    public void RecipeKeyIgnoresIngredientOrder()
    {
        Assert.Equal(
            SubstanceRecipes.Key(Medicine, [new(Salt, 2), new(Herb, 1)]),
            SubstanceRecipes.Key(Guid.NewGuid(), [new(Herb, 1), new(Salt, 2)]));
    }

    [Fact]
    public void RecipeKeyDependsOnQuantities()
    {
        Assert.NotEqual(SubstanceRecipes.Key(Medicine, [new(Salt, 2)]), SubstanceRecipes.Key(Medicine, [new(Salt, 3)]));
    }

    [Fact]
    public void EmptyRecipesOfDifferentSubstancesHaveDifferentKeys()
    {
        Assert.NotEqual(SubstanceRecipes.Key(Medicine, []), SubstanceRecipes.Key(Salt, []));
    }
}
