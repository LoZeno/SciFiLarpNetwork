using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Substances;

[Collection("Substances database")]
public sealed class SubstanceRecipeLevelTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly SubstanceTestData data = new(factory);

    private static CancellationToken Token => SubstanceTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SubstanceWithARecipeKeepsItsLevel()
    {
        var substance = await PoisonAsync(recipeLevel: 99);

        Assert.Equal(99, substance.RecipeLevel);
    }

    [Fact]
    public async Task SubstanceWithoutARecipeHasLevelZero()
    {
        var definition = (await data.DefinitionAsync("Poison", SubstanceRole.Toxin)) with { RecipeLevel = 4 };

        var substance = (await data.CreateAsync(definition)).Value!;

        Assert.Equal(0, substance.RecipeLevel);
    }

    [Fact]
    public async Task EditChangesTheLevel()
    {
        var poison = await PoisonAsync(recipeLevel: 1);

        var result = await EditAsync(poison, recipeLevel: 2);

        Assert.Equal((2, 2L), (result.Value!.RecipeLevel, result.Value.Version));
    }

    [Fact]
    public async Task EmptyingTheRecipeResetsTheLevel()
    {
        var poison = await PoisonAsync(recipeLevel: 5);

        var result = await data.Substances.RemoveIngredientAsync(
            poison.SubstanceId, poison.Version, poison.Ingredients[0].SubstanceId, Token);

        Assert.Equal(0, result.Value!.RecipeLevel);
    }

    [Fact]
    public async Task ChangingAQuantityKeepsTheLevel()
    {
        var poison = await PoisonAsync(recipeLevel: 5);

        var result = await data.Substances.ChangeIngredientQuantityAsync(
            poison.SubstanceId, poison.Version, poison.Ingredients[0].SubstanceId, 7, Token);

        Assert.Equal(5, result.Value!.RecipeLevel);
    }

    [Fact]
    public async Task EditWithALevelAboveTheMaximumIsRejected()
    {
        var poison = await PoisonAsync(recipeLevel: 5);

        var result = await EditAsync(poison, recipeLevel: 100);

        Assert.Equal(SubstanceOutcome.InvalidRecipeLevel, result.Outcome);
    }

    private async Task<SubstanceSummary> PoisonAsync(int recipeLevel)
    {
        var salt = await data.IngredientAsync("Salt");
        var definition = (await data.DefinitionAsync("Poison", SubstanceRole.Toxin)) with { RecipeLevel = recipeLevel };
        return (await data.CreateAsync(definition, new SubstanceIngredient(salt.SubstanceId, 1))).Value!;
    }

    private Task<SubstanceResult<SubstanceSummary>> EditAsync(SubstanceSummary substance, int recipeLevel) =>
        data.Substances.UpdateSubstanceAsync(substance.SubstanceId, substance.Version,
            SubstanceTestData.Definition(substance.Name, substance.SubstanceTypeId, substance.RarityId) with { RecipeLevel = recipeLevel },
            Token);
}
