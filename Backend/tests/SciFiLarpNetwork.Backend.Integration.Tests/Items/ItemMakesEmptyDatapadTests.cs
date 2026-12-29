using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Items;

/// <summary>The mark of an item whose workbench products are empty datapads (SPEC-72).</summary>
[Collection("Items database")]
public sealed class ItemMakesEmptyDatapadTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly ItemTestData data = new(factory);

    private static CancellationToken Token => ItemTestData.Token;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ItemWithComponentsKeepsTheMark(bool isMarked)
    {
        var tablet = await TabletAsync(isMarked);

        Assert.Equal(isMarked, tablet.MakesEmptyDatapad);
    }

    [Fact]
    public async Task ItemWithoutComponentsCannotHaveTheMark()
    {
        var definition = (await data.DefinitionAsync("Tablet")) with { MakesEmptyDatapad = true };

        var item = (await data.CreateAsync(definition)).Value!;

        Assert.False(item.MakesEmptyDatapad);
    }

    [Fact]
    public async Task EditSetsTheMark()
    {
        var tablet = await TabletAsync(isMarked: false);

        var result = await data.Items.UpdateItemAsync(tablet.ItemId, tablet.Version,
            ItemTestData.Definition(tablet.Name, tablet.ItemTypeId, tablet.RarityId) with { MakesEmptyDatapad = true }, Token);

        Assert.Equal((true, 2L), (result.Value!.MakesEmptyDatapad, result.Value.Version));
    }

    [Fact]
    public async Task RemovingTheLastComponentRemovesTheMark()
    {
        var tablet = await TabletAsync(isMarked: true);

        var result = await data.Items.RemoveComponentAsync(
            tablet.ItemId, tablet.Version, tablet.Components[0].ItemId, Token);

        Assert.False(result.Value!.MakesEmptyDatapad);
    }

    [Fact]
    public async Task ChangingAQuantityKeepsTheMark()
    {
        var tablet = await TabletAsync(isMarked: true);

        var result = await data.Items.ChangeComponentQuantityAsync(
            tablet.ItemId, tablet.Version, tablet.Components[0].ItemId, 7, Token);

        Assert.True(result.Value!.MakesEmptyDatapad);
    }

    private async Task<ItemSummary> TabletAsync(bool isMarked)
    {
        var cell = await data.ItemAsync("Power cell");
        var definition = (await data.DefinitionAsync("Tablet")) with { MakesEmptyDatapad = isMarked };
        return (await data.CreateAsync(definition, new ItemComponent(cell.ItemId, 1))).Value!;
    }
}
