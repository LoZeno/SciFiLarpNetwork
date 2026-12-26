using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Workbenches.WorkbenchTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Workbenches;

/// <summary>
/// What sets the technical workbench apart: it takes item cards, and what it makes is an item that prints on an item card
/// (WEBFORM-25). The rules that are the same at every workbench are tested in <see cref="EveryLabApiTests"/> and at the
/// biochemistry lab.
/// </summary>
[Collection("Workbenches database")]
public sealed class TechnicalWorkbenchApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly Guid RequestId = new("5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01");
    private static readonly ErrorSnapshot WrongCardKind = new(HttpStatusCode.Conflict, "errors.wrongCardKind");
    private static readonly ErrorSnapshot UnknownProducts = new(HttpStatusCode.BadRequest, "errors.unknownProducts");

    private readonly WorkbenchTestData data = new(factory, TestedLab.Technical);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ScannedCardShowsItsItem()
    {
        var kira = await data.SpecialistAsync();
        var card = Assert.Single(await data.CardsAsync(await data.Items.ItemAsync("Wire"), 1));

        using var response = await data.ReadCardAsync(kira, card.ToString("N"));

        Assert.Equal("Wire", (await ReadAsync(response)).Property("name").GetString());
    }

    [Fact]
    public async Task IngredientCardIsRefused()
    {
        var kira = await data.SpecialistAsync();
        var code = Assert.Single(await data.PrintedCodesAsync(await data.Substances.IngredientAsync("Salt")));

        using var response = await data.ReadCardAsync(kira, code);

        Assert.Equal(WrongCardKind, await ErrorAsync(response));
    }

    [Fact]
    public async Task MixWithAnIngredientCardIsRefused()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsAsync(await data.Substances.IngredientAsync("Salt"), 1);

        using var response = await data.StartAsync(kira, cards);

        Assert.Equal(WrongCardKind, await ErrorAsync(response));
    }

    [Fact]
    public async Task ItemWithComponentsIsAComponentToo()
    {
        var kira = await data.SpecialistAsync();
        var scanner = (await data.ItemRecipeAsync()).Product;
        await data.Items.ItemAsync("Drone", new ItemComponent(scanner.ItemId, 1));

        Assert.Equal("made", await data.OutcomeOfAsync(kira, await data.CardsAsync(scanner, 1)));
    }

    [Fact]
    public async Task SuccessShowsTheItemWithoutItsCostAndRarity()
    {
        var product = await MadeEntityAsync(await data.ItemRecipeAsync());

        Assert.Equal(
            """{"name":"Scanner","typeName":"Type of Scanner","description":"A small kit.","effect":"Heals two wounds.","charges":3,"expiresOn":"2027-05-01","isUsedUp":false}""",
            JsonSerializer.Serialize(product.GetProperty("properties")));
    }

    [Fact]
    public async Task SuccessLinksThePictureOfTheItem()
    {
        var recipe = await data.ItemRecipeAsync();
        var pictured = (await data.Items.Images.SetImageAsync(
            recipe.Product.ItemId, recipe.Product.Version, ItemTestImages.Png(), Token)).Value!;

        var product = await MadeEntityAsync(recipe);

        Assert.Contains(pictured.ImageId!.Value.ToString("D"),
            Assert.Single(product.GetProperty("links").EnumerateArray()).GetProperty("href").GetString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SuccessUsesUpEveryCard()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.ItemRecipeAsync());
        await data.OutcomeOfAsync(kira, cards);

        Assert.Equal([false, false], await data.AreActiveAsync(cards));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task AnotherQuantityMakesNothing(int quantity)
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.ItemRecipeAsync(quantity: 2);

        Assert.Equal("nothingMade", await data.OutcomeOfAsync(kira, await data.CardsAsync(recipe.Component, quantity)));
    }

    [Fact]
    public async Task ArchivedItemCannotBeMade()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.ItemRecipeAsync();
        await ArchiveAsync(recipe.Product);

        Assert.Equal("nothingMade", await data.OutcomeOfAsync(kira, await data.CardsForAsync(recipe)));
    }

    [Fact]
    public async Task CardsOfAnArchivedComponentWork()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.ItemRecipeAsync();
        var cards = await data.CardsForAsync(recipe);
        await ArchiveAsync(recipe.Component);

        Assert.Equal("made", await data.OutcomeOfAsync(kira, cards));
    }

    [Fact]
    public async Task ItemArchivedDuringTheWaitUsesUpNothingEvenWithTheSwitchOn()
    {
        var kira = await data.SpecialistAsync();
        await data.SaveFailureUsesUpAsync(true);
        var recipe = await data.ItemRecipeAsync();
        var cards = await data.CardsForAsync(recipe);
        var attemptId = await data.StartedAsync(kira, cards);
        await ArchiveAsync(recipe.Product);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal("nothingMade", await data.OutcomeAsync(kira, attemptId));
        Assert.Equal([true, true], await data.AreActiveAsync(cards));
    }

    [Fact]
    public async Task PrintMakesACardOfTheItem()
    {
        var recipe = await data.ItemRecipeAsync();
        var productId = await ProductAsync(recipe);
        await data.PrintedAsync(productId);

        var copy = await data.Items.Copies.GetCopyAsync(await data.CopyIdAsync(productId), Token);

        Assert.Equal((recipe.Product.ItemId, true), (copy!.ItemId, copy.IsActive));
    }

    [Fact]
    public async Task RepeatedPrintMakesNoSecondCard()
    {
        var recipe = await data.ItemRecipeAsync();
        var productId = await ProductAsync(recipe);
        using var first = await data.PrintAsync([productId], RequestId);

        using var repeated = await data.PrintAsync([productId], RequestId);

        Assert.Equal((HttpStatusCode.OK, 1),
            (repeated.StatusCode, (await data.Items.Copies.GetCopiesAsync(recipe.Product.ItemId, Token))!.Count));
    }

    [Fact]
    public async Task ItemArchivedLaterStillPrints()
    {
        var recipe = await data.ItemRecipeAsync();
        var productId = await ProductAsync(recipe);
        await ArchiveAsync(recipe.Product);

        using var response = await data.PrintAsync([productId]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ItemsAndSubstancesNeverShareAPrint(bool itemFirst)
    {
        var kira = await data.Characters.SignedInAsync();
        await data.GameFlags.SaveOpenToEveryoneAsync(
            0, OpenToEveryone.Default with { BiochemistryLab = true, TechnicalWorkbench = true });
        var itemId = await data.ProductIdAsync(await data.MadeAsync(kira, await data.CardsForANewProductAsync()));
        var substanceId = await data.ProductIdAsync(
            await data.At(TestedLab.Biochemistry).MadeAsync(kira, await data.RecipeAsync()));

        using var response = await data.PrintAsync(itemFirst ? [itemId, substanceId] : [substanceId, itemId]);

        Assert.Equal((UnknownProducts, "waiting", "waiting"),
            (await ErrorAsync(response), await data.StateAsync(itemId), await data.StateAsync(substanceId)));
    }

    [Fact]
    public async Task PrintedItemIsReprintedOnItemCards()
    {
        var productId = await ProductAsync(await data.ItemRecipeAsync());
        await data.PrintedAsync(productId);

        Assert.Equal("/local/api/v1/item-cards/reprint",
            (await data.ProductsAsync("?all=true")).EntityActionHref(0, "reprint-product-card"));
    }

    private async Task<JsonElement> MadeEntityAsync(ItemRecipe recipe)
    {
        var kira = await data.SpecialistAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(recipe));
        factory.Clock.Advance(DefaultWait);
        using var response = await data.AskAsync(kira, attemptId);
        return Assert.Single((await ReadAsync(response)).Entities());
    }

    private async Task<Guid> ProductAsync(ItemRecipe recipe) =>
        await data.ProductIdAsync(await data.MadeAsync(await data.SpecialistAsync(), await data.CardsForAsync(recipe)));

    private async Task ArchiveAsync(ItemSummary item) =>
        Assert.Equal(ItemOutcome.Succeeded, (await data.Items.Items.ArchiveItemAsync(item.ItemId, Token)).Outcome);
}
