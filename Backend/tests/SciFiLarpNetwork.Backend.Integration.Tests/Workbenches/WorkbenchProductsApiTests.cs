using System.Net;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Workbenches.WorkbenchTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Workbenches;

/// <summary>What happens to a made product: the lists, the print, the hand-over and the cancellation (WEBFORM-23).</summary>
[Collection("Workbenches database")]
public sealed class WorkbenchProductsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string MyProductsRelation = "urn:scifilarnetwork:rels:character-products";

    private static readonly Guid RequestId = new("5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01");
    private static readonly ErrorSnapshot AlreadyPrinted = new(HttpStatusCode.Conflict, "errors.productAlreadyPrinted");
    private static readonly ErrorSnapshot AlreadyHandedOver = new(HttpStatusCode.Conflict, "errors.productAlreadyHandedOver");
    private static readonly ErrorSnapshot Cancelled = new(HttpStatusCode.Conflict, "errors.productCancelled");
    private static readonly ErrorSnapshot NotPrinted = new(HttpStatusCode.Conflict, "errors.productNotPrinted");

    private readonly WorkbenchTestData data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task MadeProductWaitsInTheList()
    {
        var code = await data.MadeAsync(await data.SpecialistAsync(), await data.RecipeAsync());

        var product = Assert.Single((await data.ProductsAsync()).Entities()).GetProperty("properties");

        Assert.Equal(("Venom", "Kira", "biochemistryLab", "substance", "waiting", code),
            (product.GetProperty("productName").GetString(), product.GetProperty("characterName").GetString(),
                product.GetProperty("workbench").GetString(), product.GetProperty("subjectKind").GetString(),
                product.GetProperty("state").GetString(), product.GetProperty("pickupCode").GetString()));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("?all=true", 1)]
    public async Task PrintedProductIsListedOnlyWithAll(string query, int count)
    {
        var (_, productId) = await ProductAsync();
        await data.PrintedAsync(productId);

        Assert.Equal(count, (await data.ProductsAsync(query)).Entities().Length);
    }

    [Fact]
    public async Task PickupCodeFindsAPrintedProductInAnyCase()
    {
        var (code, productId) = await ProductAsync();
        await data.PrintedAsync(productId);

        var found = (await data.ProductsAsync($"?pickupCode=%20{code.ToLowerInvariant()}%20")).EntityHrefs();

        Assert.Equal([$"{ProductsPath}/{productId:D}"], found);
    }

    [Theory]
    [InlineData("ZZZZZZ")]
    [InlineData("nonsense")]
    public async Task UnknownPickupCodeFindsNothing(string code)
    {
        await ProductAsync();

        Assert.Empty((await data.ProductsAsync($"?all=true&pickupCode={code}")).Entities());
    }

    [Fact]
    public async Task ProductListHasPagesOfFiftyNewestFirst()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync(quantity: 1);
        var oldest = await data.MadeAsync(kira, recipe);
        await data.MakeManyAsync(kira, recipe, 50);

        var first = await data.ProductsAsync();
        var second = await data.ProductsAsync("?page=2");

        Assert.Equal((50, 2, 51, oldest),
            (first.Entities().Length, first.Property("pageCount").GetInt32(), first.Property("totalCount").GetInt32(),
                Assert.Single(second.Entities()).GetProperty("properties").GetProperty("pickupCode").GetString()));
    }

    [Fact]
    public async Task ProductPageAfterTheLastOneIsTheLastOne()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync(quantity: 1);
        await data.MakeManyAsync(kira, recipe, 50);
        await data.MakeManyAsync(kira, recipe, 1);

        Assert.Equal((2, 2, 51, 1), PageOf(await data.ProductsAsync("?page=4")));
    }

    [Fact]
    public async Task ReaderSeesProductsWithoutActions()
    {
        await ProductAsync();

        var list = await data.ProductsAsync(token: await data.ReaderAsync());

        Assert.Equal(("filter-products", null, null),
            (Assert.Single(list.ActionNames()), list.EntityActionHref(0, "cancel-product"), list.EntityActionHref(0, "hand-over-product")));
    }

    [Fact]
    public async Task PrintMarksTheProductAndLinksItsCard()
    {
        var (_, productId) = await ProductAsync();
        await data.PrintedAsync(productId);

        Assert.Equal("printed", await data.StateAsync(productId));
        Assert.Equal([true], await data.AreActiveAsync(await data.CopyIdAsync(productId)));
    }

    [Fact]
    public async Task RepeatedPrintIsNotRefusedAndMakesNoSecondCard()
    {
        var (_, productId) = await ProductAsync();
        using var first = await data.PrintAsync([productId], RequestId);

        using var repeated = await data.PrintAsync([productId], RequestId);

        Assert.Equal((HttpStatusCode.OK, 1), (repeated.StatusCode, await CopyCountAsync("Venom")));
    }

    [Fact]
    public async Task OfTwoSimultaneousPrintsOnlyOneMakesACard()
    {
        var (_, productId) = await ProductAsync();
        factory.NextCommit.ArmBeforeSaveOf<WorkbenchProductPrinted>(() => data.PrintedAsync(productId));

        using var overtaken = await data.PrintAsync([productId]);

        Assert.Equal((AlreadyPrinted, 1), (await ErrorAsync(overtaken), await CopyCountAsync("Venom")));
    }

    [Fact]
    public async Task TwoSimultaneousCopiesOfOnePrintBothSucceed()
    {
        var (_, productId) = await ProductAsync();
        factory.NextCommit.ArmBeforeSaveOf<WorkbenchProductPrinted>(async () =>
        {
            using var copy = await data.PrintAsync([productId], RequestId);
        });

        using var response = await data.PrintAsync([productId], RequestId);

        Assert.Equal((HttpStatusCode.OK, 1), (response.StatusCode, await CopyCountAsync("Venom")));
    }

    [Fact]
    public async Task PrintIdentifierWithAnotherProductOfTheSameSubstanceIsRefused()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync();
        var first = await data.ProductIdAsync(await data.MadeAsync(kira, recipe));
        var second = await data.ProductIdAsync(await data.MadeAsync(kira, recipe));
        using var printed = await data.PrintAsync([first], RequestId);

        using var response = await data.PrintAsync([second], RequestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.substancePrintIdInUse"), await ErrorAsync(response));
    }

    [Fact]
    public async Task EveryProductInAPrintGetsItsOwnCard()
    {
        var kira = await data.SpecialistAsync();
        var venom = await data.RecipeAsync();
        var stim = await data.RecipeAsync("Stim", SubstanceRole.Drug);
        Guid[] products =
        [
            await data.ProductIdAsync(await data.MadeAsync(kira, venom)),
            await data.ProductIdAsync(await data.MadeAsync(kira, stim)),
            await data.ProductIdAsync(await data.MadeAsync(kira, venom))
        ];
        await data.PrintedAsync(products);

        var printed = new List<Guid>();
        foreach (var productId in products)
        {
            var copy = await data.Substances.Copies.GetCopyAsync(await data.CopyIdAsync(productId), Token);
            printed.Add(copy!.SubstanceId);
        }

        Assert.Equal([venom.Product.SubstanceId, stim.Product.SubstanceId, venom.Product.SubstanceId], printed);
        Assert.Equal((2, 1), (await CopyCountAsync("Venom"), await CopyCountAsync("Stim")));
    }

    [Fact]
    public async Task PrintWithOnePrintedProductPrintsNothing()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync();
        var printed = await data.ProductIdAsync(await data.MadeAsync(kira, recipe));
        var waiting = await data.ProductIdAsync(await data.MadeAsync(kira, recipe));
        await data.PrintedAsync(printed);

        using var response = await data.PrintAsync([waiting, printed]);

        Assert.Equal((AlreadyPrinted, "waiting"), (await ErrorAsync(response), await data.StateAsync(waiting)));
    }

    [Fact]
    public async Task UnknownProductIsNamedInTheRefusedPrint()
    {
        await data.SpecialistAsync();
        var unknown = Guid.NewGuid();

        using var response = await data.PrintAsync([unknown]);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.unknownProducts"), await ErrorAsync(response));
        Assert.Equal(unknown,
            (await ReadAsync(response)).Property("errors").GetProperty("productIds").EnumerateArray().Single().GetGuid());
    }

    [Fact]
    public async Task ProductOfASubstanceArchivedLaterStillPrints()
    {
        var recipe = await data.RecipeAsync();
        var productId = await data.ProductIdAsync(await data.MadeAsync(await data.SpecialistAsync(), recipe));
        await data.Substances.ArchivedAsync(recipe.Product);

        using var response = await data.PrintAsync([productId]);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task HandOverWithTheCodeInAnyCaseClosesTheProduct()
    {
        var (code, productId) = await PrintedProductAsync();

        using var response = await data.HandOverAsync(productId, code.ToLowerInvariant());

        Assert.Equal("handedOver", (await ReadAsync(response)).Property("state").GetString());
    }

    [Theory]
    [InlineData("ZZZZZZ")]
    [InlineData("")]
    [InlineData(null)]
    public async Task HandOverWithAWrongCodeIsRefused(string? code)
    {
        var (_, productId) = await PrintedProductAsync();

        using var response = await data.HandOverAsync(productId, code);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.wrongPickupCode"), await ErrorAsync(response));
    }

    [Fact]
    public async Task WaitingProductCannotBeHandedOver()
    {
        var (code, productId) = await ProductAsync();

        using var response = await data.HandOverAsync(productId, code);

        Assert.Equal(NotPrinted, await ErrorAsync(response));
    }

    [Fact]
    public async Task RepeatedHandOverReturnsTheFirstResult()
    {
        var (code, productId) = await PrintedProductAsync();
        using var first = await data.HandOverAsync(productId, code, RequestId);

        using var repeated = await data.HandOverAsync(productId, code, RequestId);

        Assert.Equal(await first.Content.ReadAsStringAsync(Token), await repeated.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task OfTwoSimultaneousHandOversOneSucceeds()
    {
        var (code, productId) = await PrintedProductAsync();
        HttpStatusCode winner = default;
        factory.NextCommit.ArmBeforeSaveOf<WorkbenchProductHandedOver>(async () =>
        {
            using var other = await data.HandOverAsync(productId, code);
            winner = other.StatusCode;
        });

        using var overtaken = await data.HandOverAsync(productId, code);

        Assert.Equal((HttpStatusCode.OK, AlreadyHandedOver), (winner, await ErrorAsync(overtaken)));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task CancellingFreesThePickupCode(bool isPrinted)
    {
        var (code, productId) = isPrinted ? await PrintedProductAsync() : await ProductAsync();

        using var response = await data.CancelAsync(productId, sawPrinted: isPrinted);

        Assert.Equal(("cancelled", 0),
            ((await ReadAsync(response)).Property("state").GetString(),
                (await data.ProductsAsync($"?pickupCode={code}")).Entities().Length));
    }

    [Fact]
    public async Task CancellingAPrintedProductStopsItsCard()
    {
        var (_, productId) = await PrintedProductAsync();
        var copyId = await data.CopyIdAsync(productId);

        using var response = await data.CancelAsync(productId, sawPrinted: true);

        Assert.Equal([false], await data.AreActiveAsync(copyId));
    }

    [Fact]
    public async Task ProductWhoseCardIsAlreadyDeactivatedCanBeCancelled()
    {
        var (_, productId) = await PrintedProductAsync();
        await data.UseUpAsync(await data.CopyIdAsync(productId));

        using var response = await data.CancelAsync(productId, sawPrinted: true);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task InputCardsStayUsedUpAfterACancellation()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        var attemptId = await data.StartedAsync(kira, cards);
        factory.Clock.Advance(DefaultWait);
        await data.OutcomeAsync(kira, attemptId);
        var productId = Assert.Single((await data.ProductsAsync()).Entities())
            .GetProperty("properties").GetProperty("productId").GetGuid();

        using var response = await data.CancelAsync(productId);

        Assert.Equal([false, false], await data.AreActiveAsync(cards));
    }

    [Fact]
    public async Task ReaderCannotCancel()
    {
        var (_, productId) = await ProductAsync();

        using var response = await data.CancelAsync(productId, token: await data.ReaderAsync());

        Assert.Equal((HttpStatusCode.Forbidden, "waiting"), (response.StatusCode, await data.StateAsync(productId)));
    }

    [Fact]
    public async Task HandedOverProductCannotBeCancelled()
    {
        var (code, productId) = await PrintedProductAsync();
        using var handedOver = await data.HandOverAsync(productId, code);

        using var response = await data.CancelAsync(productId, sawPrinted: true);

        Assert.Equal(AlreadyHandedOver, await ErrorAsync(response));
    }

    [Fact]
    public async Task CancelledProductCannotBePrinted()
    {
        var (_, productId) = await CancelledProductAsync();

        using var response = await data.PrintAsync([productId]);

        Assert.Equal(Cancelled, await ErrorAsync(response));
    }

    [Fact]
    public async Task CancelledProductCannotBeHandedOver()
    {
        var (code, productId) = await CancelledProductAsync();

        using var response = await data.HandOverAsync(productId, code);

        Assert.Equal(Cancelled, await ErrorAsync(response));
    }

    [Fact]
    public async Task CancelledProductCannotBeCancelledAgain()
    {
        var (_, productId) = await CancelledProductAsync();

        using var response = await data.CancelAsync(productId);

        Assert.Equal(Cancelled, await ErrorAsync(response));
    }

    [Fact]
    public async Task RepeatedCancellationReturnsTheFirstResult()
    {
        var (_, productId) = await ProductAsync();
        using var first = await data.CancelAsync(productId, requestId: RequestId);

        using var repeated = await data.CancelAsync(productId, requestId: RequestId);

        Assert.Equal(await first.Content.ReadAsStringAsync(Token), await repeated.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task CancellingAsWaitingAProductPrintedMeanwhileIsRefused()
    {
        var (_, productId) = await ProductAsync();
        factory.NextCommit.ArmBeforeSaveOf<WorkbenchProductCancelled>(() => data.PrintedAsync(productId));

        using var response = await data.CancelAsync(productId);

        Assert.Equal((AlreadyPrinted, "printed"), (await ErrorAsync(response), await data.StateAsync(productId)));
    }

    [Fact]
    public async Task OfASimultaneousCancellationAndHandOverOneSucceeds()
    {
        var (code, productId) = await PrintedProductAsync();
        factory.NextCommit.ArmBeforeSaveOf<WorkbenchProductCancelled>(async () =>
        {
            using var handedOver = await data.HandOverAsync(productId, code);
        });

        using var response = await data.CancelAsync(productId, sawPrinted: true);

        Assert.Equal((AlreadyHandedOver, "handedOver"), (await ErrorAsync(response), await data.StateAsync(productId)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ClosingALostRequestSaysWhetherItWasCarriedOut(bool wasCarriedOut)
    {
        var (_, productId) = await ProductAsync();
        if (wasCarriedOut)
        {
            using var cancelled = await data.CancelAsync(productId, requestId: RequestId);
        }

        using var response = await data.CloseRequestAsync(RequestId, "cancel");

        Assert.Equal(wasCarriedOut, (await ReadAsync(response)).Property("succeeded").GetBoolean());
    }

    [Fact]
    public async Task LateCopyOfAClosedCancellationIsRefused()
    {
        var (_, productId) = await ProductAsync();
        using var closed = await data.CloseRequestAsync(RequestId, "cancel");

        using var response = await data.CancelAsync(productId, requestId: RequestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestCancelled"), await ErrorAsync(response));
    }

    [Fact]
    public async Task CharacterWhoseAccessEndedStillReadsItsProducts()
    {
        var kira = await data.SpecialistAsync();
        var code = await data.MadeAsync(kira, await data.RecipeAsync());
        await data.LoseSkillsAsync(kira);

        var product = Assert.Single((await MyProductsAsync(kira)).Entities()).GetProperty("properties");

        Assert.Equal(("Venom", code, "waiting"),
            (product.GetProperty("name").GetString(), product.GetProperty("pickupCode").GetString(),
                product.GetProperty("state").GetString()));
    }

    [Fact]
    public async Task HomeOffersMyProductsWhileOneCanBeCollected()
    {
        var kira = await data.SpecialistAsync();
        await data.MadeAsync(kira, await data.RecipeAsync());
        await data.LoseSkillsAsync(kira);

        Assert.Equal(MyProductsPath, await MyProductsLinkAsync(kira));
    }

    [Fact]
    public async Task HomeStopsOfferingMyProductsOnceNothingIsLeftToCollect()
    {
        var kira = await data.SpecialistAsync();
        var productId = await data.ProductIdAsync(await data.MadeAsync(kira, await data.RecipeAsync()));
        using var cancelled = await data.CancelAsync(productId);

        Assert.Null(await MyProductsLinkAsync(kira));
    }

    [Theory]
    [InlineData("", 0)]
    [InlineData("?all=true", 1)]
    public async Task MyProductsShowsCancelledOnesOnlyWithAll(string query, int count)
    {
        var kira = await data.SpecialistAsync();
        var productId = await data.ProductIdAsync(await data.MadeAsync(kira, await data.RecipeAsync()));
        using var cancelled = await data.CancelAsync(productId);

        Assert.Equal(count, (await MyProductsAsync(kira, query)).Entities().Length);
    }

    [Fact]
    public async Task MyProductsHasPagesOfTwentyNewestFirst()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync(quantity: 1);
        var oldest = await data.MadeAsync(kira, recipe);
        await data.MakeManyAsync(kira, recipe, 20);

        var first = await MyProductsAsync(kira);
        var second = await MyProductsAsync(kira, "?page=2");

        Assert.Equal((20, 2, oldest),
            (first.Entities().Length, first.Property("pageCount").GetInt32(),
                Assert.Single(second.Entities()).GetProperty("properties").GetProperty("pickupCode").GetString()));
    }

    [Fact]
    public async Task MyProductsPageAfterTheLastOneIsTheLastOne()
    {
        var kira = await data.SpecialistAsync();
        await data.MakeManyAsync(kira, await data.RecipeAsync(quantity: 1), 21);

        Assert.Equal((2, 2, 21, 1), PageOf(await MyProductsAsync(kira, "?page=4")));
    }

    [Fact]
    public async Task MyProductsHidesThoseOfOtherCharacters()
    {
        await data.MadeAsync(await data.SpecialistAsync(), await data.RecipeAsync());
        var zed = await data.Characters.SignedInAsync("Zed", "zed");

        Assert.Empty((await MyProductsAsync(zed, "?all=true")).Entities());
    }

    private static (int Number, int Count, int Total, int Shown) PageOf(SirenDocument page) =>
        (page.Property("pageNumber").GetInt32(), page.Property("pageCount").GetInt32(),
            page.Property("totalCount").GetInt32(), page.Entities().Length);

    private async Task<(string Code, Guid ProductId)> ProductAsync()
    {
        var code = await data.MadeAsync(await data.SpecialistAsync(), await data.RecipeAsync());
        return (code, await data.ProductIdAsync(code));
    }

    private async Task<(string Code, Guid ProductId)> PrintedProductAsync()
    {
        var product = await ProductAsync();
        await data.PrintedAsync(product.ProductId);
        return product;
    }

    private async Task<(string Code, Guid ProductId)> CancelledProductAsync()
    {
        var product = await ProductAsync();
        using var response = await data.CancelAsync(product.ProductId);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return product;
    }

    private async Task<int> CopyCountAsync(string substanceName)
    {
        var page = await data.Substances.Substances.GetSubstancesAsync(new SubstanceQuery(substanceName, null, true, 1), Token);
        var substance = page.Substances.Single(found => found.Name == substanceName);
        return (await data.Substances.Copies.GetCopiesAsync(substance.SubstanceId, Token))!.Count;
    }

    private async Task<SirenDocument> MyProductsAsync(SignedInCharacter character, string query = "")
    {
        using var response = await data.Characters.SendAsync(character, HttpMethod.Get, $"{MyProductsPath}{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await ReadAsync(response);
    }

    private async Task<string?> MyProductsLinkAsync(SignedInCharacter character)
    {
        using var response = await data.Characters.SendAsync(
            character, HttpMethod.Get, "/local/api/v1/device/character-session");
        return (await ReadAsync(response)).LinkHref(MyProductsRelation);
    }
}
