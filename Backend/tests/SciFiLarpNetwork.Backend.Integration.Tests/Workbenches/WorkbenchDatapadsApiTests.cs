using System.Net;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Domain.Events.DatapadEvents;
using SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Datapads;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Workbenches.WorkbenchTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Workbenches;

/// <summary>Workbench products whose item makes an empty datapad: the print creates it, the cancellation retires it (SPEC-72).</summary>
[Collection("Workbenches database")]
public sealed class WorkbenchDatapadsApiTests : IAsyncLifetime
{
    private static readonly Guid RequestId = new("5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01");
    private static readonly ErrorSnapshot AlreadyPrinted = new(HttpStatusCode.Conflict, "errors.productAlreadyPrinted");
    private static readonly ErrorSnapshot UnknownProducts = new(HttpStatusCode.BadRequest, "errors.unknownProducts");

    private readonly AdministratorAuthenticationFactory factory;
    private readonly WorkbenchTestData data;
    private readonly DatapadReaderTestData reader;

    public WorkbenchDatapadsApiTests(AdministratorAuthenticationFactory factory)
    {
        this.factory = factory;
        data = new WorkbenchTestData(factory, TestedLab.Technical);
        reader = new DatapadReaderTestData(factory, data.Characters);
    }

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ProductIsListedAsADatapad()
    {
        await ProductAsync();

        Assert.Equal("datapad", await CardKindAsync());
    }

    [Fact]
    public async Task PlayerSeesTheDetailsOfTheItem()
    {
        var kira = await data.SpecialistAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(await TabletAsync()));
        factory.Clock.Advance(DefaultWait);

        using var response = await data.AskAsync(kira, attemptId);

        Assert.Equal("Tablet",
            Assert.Single((await ReadAsync(response)).Entities()).GetProperty("properties").GetProperty("name").GetString());
    }

    [Theory]
    [InlineData(true, "datapad")]
    [InlineData(false, "item")]
    public async Task MarkChangedAfterTheStartDoesNotChangeTheProduct(bool wasMarked, string cardKind)
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.ItemRecipeAsync("Tablet", makesEmptyDatapad: wasMarked);
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(recipe));
        await MarkAsync(recipe.Product, !wasMarked);
        factory.Clock.Advance(DefaultWait);
        await data.OutcomeAsync(kira, attemptId);

        Assert.Equal(cardKind, await CardKindAsync());
    }

    [Fact]
    public async Task MarkRemovedAfterTheProductIsMadeStillPrintsADatapad()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await TabletAsync();
        var productId = await MadeAsync(kira, recipe);
        await MarkAsync(recipe.Product, false);

        await data.PrintedAsync(productId);

        Assert.Single(await DatapadsAsync());
    }

    [Fact]
    public async Task ThreeProductsOfOneItemBecomeThreeNumberedDatapads()
    {
        await data.PrintedAsync(await ThreeProductsAsync());

        Assert.Equal(["Tablet 1", "Tablet 2", "Tablet 3"], (await DatapadsAsync()).Select(datapad => datapad.Name).Order());
    }

    [Fact]
    public async Task EachDatapadOfAPrintHasItsOwnAccessCode()
    {
        await data.PrintedAsync(await ThreeProductsAsync());

        Assert.Equal(3, (await DatapadsAsync()).Select(datapad => datapad.AccessCode).Distinct().Count());
    }

    [Fact]
    public async Task EachDatapadOfAPrintHasOneCardOfItsOwn()
    {
        var products = await ThreeProductsAsync();
        await data.PrintedAsync(products);

        var cards = new List<(Guid Datapad, int Cards)>();
        foreach (var productId in products)
        {
            var copy = await reader.Datapads.Copies.GetCopyAsync(await data.CopyIdAsync(productId), Token);
            cards.Add((copy!.DatapadId, (await reader.Datapads.Copies.GetCopiesAsync(copy.DatapadId, Token))!.Count));
        }

        Assert.Equal((3, true), (cards.Select(card => card.Datapad).Distinct().Count(), cards.All(card => card.Cards == 1)));
    }

    [Fact]
    public async Task FileCopiedToOneDatapadIsNotOnTheOthers()
    {
        await data.PrintedAsync(await ThreeProductsAsync());
        var changed = (await DatapadsAsync())[0];

        await reader.Datapads.FileAsync(changed, DatapadTestData.File());

        Assert.Equal([0, 0, 1], (await DatapadsAsync()).Select(datapad => datapad.Files.Count).Order());
    }

    [Fact]
    public async Task NewDatapadIsEmptyReadWriteAndUnprotected()
    {
        var datapad = await PrintedDatapadAsync();

        Assert.Equal((0, 0, true, 0, "A small kit."),
            (datapad.Folders.Count, datapad.Files.Count, datapad.IsReadWrite, datapad.HackingDifficulty, datapad.Description));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task PlayerOpensTheNewDatapad(bool byQrCode)
    {
        var kira = await data.SpecialistAsync();
        var datapad = await PrintedDatapadAsync(kira);

        using var response = await reader.OpenAsync(kira, byQrCode ? await QrCodeAsync(datapad) : datapad.AccessCode);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task UsedNameTakesTheNextFreeNumber(bool isArchived)
    {
        var existing = await reader.Datapads.DatapadAsync("TABLET 1");
        if (isArchived)
        {
            await reader.Datapads.ArchivedAsync(existing);
        }

        var productId = await ProductAsync();
        await data.PrintedAsync(productId);

        Assert.Equal("Tablet 2", (await DatapadOfAsync(productId)).Name);
    }

    [Fact]
    public async Task ItemWithTheLongestNameMakesADatapad()
    {
        var kira = await data.SpecialistAsync();
        var component = await data.Items.ItemAsync("Wire");
        var definition = await data.Items.DefinitionAsync("Tablet") with
        {
            Name = new string('T', 64),
            MakesEmptyDatapad = true
        };
        var item = (await data.Items.CreateAsync(
            definition, new Domain.Items.ItemComponent(component.ItemId, 1))).Value!;
        var productId = await MadeAsync(kira, new ItemRecipe(item, component, 1));
        await data.PrintedAsync(productId);

        Assert.Equal(new string('T', 62) + " 1", (await DatapadOfAsync(productId)).Name);
    }

    [Fact]
    public async Task ProductLinksToItsDatapad()
    {
        var productId = await ProductAsync();
        await data.PrintedAsync(productId);

        Assert.Equal((await DatapadsAsync()).Single().DatapadId,
            (await data.ProductAsync(productId)).Property("datapadId").GetGuid());
    }

    [Fact]
    public async Task RepeatedPrintCreatesNoSecondDatapad()
    {
        var productId = await ProductAsync();
        using var first = await data.PrintAsync([productId], RequestId);

        using var repeated = await data.PrintAsync([productId], RequestId);

        Assert.Equal((HttpStatusCode.OK, 1), (repeated.StatusCode, (await DatapadsAsync()).Count));
    }

    [Fact]
    public async Task OfTwoSimultaneousPrintsOnlyOneCreatesADatapad()
    {
        var productId = await ProductAsync();
        factory.NextCommit.ArmBeforeSaveOf<WorkbenchProductPrinted>(() => data.PrintedAsync(productId));

        using var overtaken = await data.PrintAsync([productId]);

        Assert.Equal((AlreadyPrinted, 1), (await ErrorAsync(overtaken), (await DatapadsAsync()).Count));
    }

    [Fact]
    public async Task NameTakenDuringThePrintGivesTheNextNumber()
    {
        var productId = await ProductAsync();
        factory.NextCommit.ArmBeforeSaveOf<WorkbenchProductPrinted>(
            async () => await reader.Datapads.DatapadAsync("Tablet 1"));

        await data.PrintedAsync(productId);

        Assert.Equal("Tablet 2", (await DatapadOfAsync(productId)).Name);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task DatapadsAndItemsNeverShareAPrint(bool datapadFirst)
    {
        var kira = await data.SpecialistAsync();
        var datapadProduct = await MadeAsync(kira, await TabletAsync());
        var itemProduct = await MadeAsync(kira, await data.ItemRecipeAsync());

        using var response = await data.PrintAsync(
            datapadFirst ? [datapadProduct, itemProduct] : [itemProduct, datapadProduct]);

        Assert.Equal((UnknownProducts, 0, "waiting", "waiting"),
            (await ErrorAsync(response), (await DatapadsAsync()).Count, await data.StateAsync(datapadProduct),
                await data.StateAsync(itemProduct)));
    }

    [Fact]
    public async Task PrintWithOnePrintedProductCreatesNoDatapad()
    {
        var products = await ThreeProductsAsync();
        await data.PrintedAsync(products[0]);

        using var response = await data.PrintAsync(products);

        Assert.Equal((AlreadyPrinted, 1), (await ErrorAsync(response), (await DatapadsAsync()).Count));
    }

    [Fact]
    public async Task PrintedDatapadIsReprintedOnDatapadCards()
    {
        await PrintedDatapadAsync();

        Assert.Equal("/local/api/v1/datapad-cards/reprint",
            (await data.ProductsAsync("?all=true")).EntityActionHref(0, "reprint-product-card"));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CancelledDatapadOpensNoMore(bool byQrCode)
    {
        var kira = await data.SpecialistAsync();
        var productId = await MadeAsync(kira, await TabletAsync());
        await data.PrintedAsync(productId);
        var printed = await DatapadOfAsync(productId);
        var code = byQrCode ? await QrCodeAsync(printed) : printed.AccessCode;
        using var cancelled = await data.CancelAsync(productId, sawPrinted: true);

        using var response = await reader.OpenAsync(kira, code);

        Assert.NotEqual(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task CancellingArchivesTheDatapad()
    {
        var productId = await ProductAsync();
        await data.PrintedAsync(productId);

        using var cancelled = await data.CancelAsync(productId, sawPrinted: true);

        Assert.True((await DatapadOfAsync(productId)).IsArchived);
    }

    [Fact]
    public async Task DatapadArchivedAlreadyDoesNotStopTheCancellation()
    {
        var productId = await ProductAsync();
        await data.PrintedAsync(productId);
        await reader.Datapads.ArchivedAsync(await DatapadOfAsync(productId));

        using var response = await data.CancelAsync(productId, sawPrinted: true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task OfASimultaneousCancellationAndHandOverTheDatapadStaysWhenHandedOver()
    {
        var kira = await data.SpecialistAsync();
        var code = await data.MadeAsync(kira, await data.CardsForAsync(await TabletAsync()));
        var productId = await data.ProductIdAsync(code);
        await data.PrintedAsync(productId);
        factory.NextCommit.ArmBeforeSaveOf<WorkbenchProductCancelled>(async () =>
        {
            using var handedOver = await data.HandOverAsync(productId, code);
        });

        using var response = await data.CancelAsync(productId, sawPrinted: true);

        Assert.Equal((HttpStatusCode.Conflict, false), (response.StatusCode, (await DatapadOfAsync(productId)).IsArchived));
    }

    [Fact]
    public async Task CreationIsRecordedWithTheProductAndWhoPrinted()
    {
        var productId = await ProductAsync();
        await data.PrintedAsync(productId);
        var datapad = await DatapadOfAsync(productId);
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();

        var first = (await session.Events.FetchStreamAsync(datapad.DatapadId, token: Token))[0];

        Assert.Equal((productId, (await factory.LoadAccountDocumentsAsync()).Single().Id.ToString("D")),
            (Assert.IsType<DatapadCreated>(first.Data).WorkbenchProductId, first.UserName));
    }

    [Fact]
    public async Task PrintingTheItemItselfStillMakesItemCards()
    {
        var tablet = (await TabletAsync()).Product;

        await data.CardsAsync(tablet, 1);

        Assert.Equal((1, 0),
            ((await data.Items.Copies.GetCopiesAsync(tablet.ItemId, Token))!.Count, (await DatapadsAsync()).Count));
    }

    private Task<ItemRecipe> TabletAsync() => data.ItemRecipeAsync("Tablet", makesEmptyDatapad: true);

    private async Task<Guid> MadeAsync(SignedInCharacter character, ItemRecipe recipe) =>
        await data.ProductIdAsync(await data.MadeAsync(character, await data.CardsForAsync(recipe)));

    private async Task<Guid> ProductAsync() => await MadeAsync(await data.SpecialistAsync(), await TabletAsync());

    private async Task<Guid[]> ThreeProductsAsync()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await TabletAsync();
        return [await MadeAsync(kira, recipe), await MadeAsync(kira, recipe), await MadeAsync(kira, recipe)];
    }

    private async Task<DatapadDetails> PrintedDatapadAsync(SignedInCharacter? character = null)
    {
        var productId = await MadeAsync(character ?? await data.SpecialistAsync(), await TabletAsync());
        await data.PrintedAsync(productId);
        return await DatapadOfAsync(productId);
    }

    private async Task<DatapadDetails> DatapadOfAsync(Guid productId) =>
        (await reader.Datapads.Datapads.GetDatapadAsync(
            (await data.ProductAsync(productId)).Property("datapadId").GetGuid(), Token))!;

    private async Task<IReadOnlyList<DatapadDetails>> DatapadsAsync()
    {
        await using var session = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        var created = await session.Events.QueryRawEventDataOnly<DatapadCreated>().ToListAsync(Token);
        var datapads = new List<DatapadDetails>();
        foreach (var datapad in created)
        {
            datapads.Add((await reader.Datapads.Datapads.GetDatapadAsync(datapad.DatapadId, Token))!);
        }

        return datapads;
    }

    private async Task<string> QrCodeAsync(DatapadDetails datapad) =>
        Assert.Single((await reader.Datapads.Copies.GetCopiesAsync(datapad.DatapadId, Token))!).QrCode;

    private async Task<string?> CardKindAsync() =>
        Assert.Single((await data.ProductsAsync()).Entities()).GetProperty("properties").GetProperty("cardKind").GetString();

    private async Task MarkAsync(ItemSummary item, bool isMarked) =>
        Assert.Equal(ItemOutcome.Succeeded, (await data.Items.Items.UpdateItemAsync(item.ItemId, item.Version,
            ItemTestData.Definition(item.Name, item.ItemTypeId, item.RarityId) with { MakesEmptyDatapad = isMarked }, Token)).Outcome);
}
