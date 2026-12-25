using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Items;

[Collection("Items database")]
public sealed class ItemRecipeLevelTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly ItemTestData data = new(factory);

    private static CancellationToken Token => ItemTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ItemWithComponentsKeepsItsLevel()
    {
        var blaster = await BlasterAsync(recipeLevel: 99);

        Assert.Equal(99, blaster.RecipeLevel);
    }

    [Fact]
    public async Task ItemWithoutComponentsHasLevelZero()
    {
        var definition = (await data.DefinitionAsync("Blaster")) with { RecipeLevel = 4 };

        var item = (await data.CreateAsync(definition)).Value!;

        Assert.Equal(0, item.RecipeLevel);
    }

    [Fact]
    public async Task EditChangesTheLevel()
    {
        var blaster = await BlasterAsync(recipeLevel: 1);

        var result = await EditAsync(blaster, recipeLevel: 2);

        Assert.Equal((2, 2L), (result.Value!.RecipeLevel, result.Value.Version));
    }

    [Fact]
    public async Task RemovingTheLastComponentResetsTheLevel()
    {
        var blaster = await BlasterAsync(recipeLevel: 5);

        var result = await data.Items.RemoveComponentAsync(
            blaster.ItemId, blaster.Version, blaster.Components[0].ItemId, Token);

        Assert.Equal(0, result.Value!.RecipeLevel);
    }

    [Fact]
    public async Task ChangingAQuantityKeepsTheLevel()
    {
        var blaster = await BlasterAsync(recipeLevel: 5);

        var result = await data.Items.ChangeComponentQuantityAsync(
            blaster.ItemId, blaster.Version, blaster.Components[0].ItemId, 7, Token);

        Assert.Equal(5, result.Value!.RecipeLevel);
    }

    [Fact]
    public async Task EditWithALevelAboveTheMaximumIsRejected()
    {
        var blaster = await BlasterAsync(recipeLevel: 5);

        var result = await EditAsync(blaster, recipeLevel: 100);

        Assert.Equal(ItemOutcome.InvalidRecipeLevel, result.Outcome);
    }

    private async Task<ItemSummary> BlasterAsync(int recipeLevel)
    {
        var cell = await data.ItemAsync("Power cell");
        var definition = (await data.DefinitionAsync("Blaster")) with { RecipeLevel = recipeLevel };
        return (await data.CreateAsync(definition, new ItemComponent(cell.ItemId, 1))).Value!;
    }

    private Task<ItemResult<ItemSummary>> EditAsync(ItemSummary item, int recipeLevel) =>
        data.Items.UpdateItemAsync(item.ItemId, item.Version,
            ItemTestData.Definition(item.Name, item.ItemTypeId, item.RarityId) with { RecipeLevel = recipeLevel }, Token);
}
