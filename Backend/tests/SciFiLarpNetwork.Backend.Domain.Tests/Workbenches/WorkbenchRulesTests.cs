using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Workbenches;

public sealed class WorkbenchRulesTests
{
    [Fact]
    public void AMixCanHoldTheLargestSubstanceRecipe() =>
        Assert.InRange(SubstanceRecipes.MaximumIngredients * SubstanceRecipes.MaximumQuantity, 1, WorkbenchRules.MaximumCards);

    [Fact]
    public void AMixCanHoldTheLargestItemRecipe() =>
        Assert.InRange(ItemRecipes.MaximumComponents * ItemRecipes.MaximumQuantity, 1, WorkbenchRules.MaximumCards);
}
