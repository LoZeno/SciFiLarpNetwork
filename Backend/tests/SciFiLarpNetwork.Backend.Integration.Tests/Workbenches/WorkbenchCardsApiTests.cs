using System.Net;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Copies;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Workbenches;

/// <summary>Which cards go on the bench of the biochemistry lab (WEBFORM-23).</summary>
[Collection("Workbenches database")]
public sealed class WorkbenchCardsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly WorkbenchTestData data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task UnknownWorkbenchIsNotFound()
    {
        var kira = await data.SpecialistAsync();

        using var response = await data.Characters.SendAsync(kira, HttpMethod.Get, "/local/api/v1/device/workbenches/kitchen");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ScreenSaysWhetherAFailureUsesUpTheCards(bool usesUp)
    {
        var kira = await data.SpecialistAsync();
        await data.SaveFailureUsesUpAsync(usesUp);

        using var response = await data.Characters.SendAsync(kira, HttpMethod.Get, data.ScreenPath);

        Assert.Equal(usesUp, (await ReadAsync(response)).Property("failureUsesUpCards").GetBoolean());
    }

    [Fact]
    public async Task ScannedCardShowsItsIngredient()
    {
        var kira = await data.SpecialistAsync();
        var code = Assert.Single(await data.PrintedCodesAsync(await data.Substances.IngredientAsync("Salt")));

        using var response = await data.ReadCardAsync(kira, code);

        var card = await ReadAsync(response);
        Assert.Equal((Guid.Parse(code), "Salt"), (card.Property("cardId").GetGuid(), card.Property("name").GetString()));
    }

    [Fact]
    public async Task TypedCodeIsTheSameCard()
    {
        var kira = await data.SpecialistAsync();
        var code = Assert.Single(await data.PrintedCodesAsync(await data.Substances.IngredientAsync("Salt")));
        var typed = await PrintedCodes.OfAsync(factory, code);

        using var response = await data.ReadCardAsync(kira, typed);

        Assert.Equal(Guid.Parse(code), (await ReadAsync(response)).Property("cardId").GetGuid());
    }

    [Fact]
    public async Task CardScannedTwiceIsRefused()
    {
        var kira = await data.SpecialistAsync();
        var code = Assert.Single(await data.PrintedCodesAsync(await data.Substances.IngredientAsync("Salt")));

        using var response = await data.ReadCardAsync(kira, code, Guid.Parse(code));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.cardAlreadyOnBench"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UsedUpCardIsRefused()
    {
        var kira = await data.SpecialistAsync();
        var code = Assert.Single(await data.PrintedCodesAsync(await data.Substances.IngredientAsync("Salt")));
        await data.UseUpAsync(Guid.Parse(code));

        using var response = await data.ReadCardAsync(kira, code);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.cardUsedUp"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData(SubstanceRole.Medicine)]
    [InlineData(SubstanceRole.Toxin)]
    [InlineData(SubstanceRole.Drug)]
    public async Task CardOfAProductIsRefused(SubstanceRole role)
    {
        var kira = await data.SpecialistAsync();
        var code = Assert.Single(await data.PrintedCodesAsync(await data.Substances.SubstanceAsync("Stim", role)));

        using var response = await data.ReadCardAsync(kira, code);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.wrongCardKind"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ItemCardIsRefused()
    {
        var kira = await data.SpecialistAsync();
        var items = new ItemTestData(factory);
        var printed = await items.Prints.PrintAsync(Guid.NewGuid(), [(await items.ItemAsync()).ItemId], 1, Token);

        using var response = await data.ReadCardAsync(kira, printed.Value!.Cards[0].QrCode);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.wrongCardKind"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData("11112222333344445555666677778888")]
    [InlineData("nonsense")]
    [InlineData("")]
    [InlineData(null)]
    public async Task UnknownCodeIsRefused(string? code)
    {
        var kira = await data.SpecialistAsync();

        using var response = await data.ReadCardAsync(kira, code);

        Assert.Equal("errors.codeNotRecognized", (await ErrorAsync(response)).Code);
    }

    [Fact]
    public async Task CardPastItsExpiryDateIsAccepted()
    {
        var kira = await data.SpecialistAsync();
        var definition = (await data.Substances.DefinitionAsync("Old salt", SubstanceRole.Ingredient))
            with
        { ExpiresOn = new DateOnly(2020, 1, 1) };
        var code = Assert.Single(await data.PrintedCodesAsync((await data.Substances.CreateAsync(definition)).Value!));

        using var response = await data.ReadCardAsync(kira, code);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task CardOfAnArchivedIngredientIsAccepted()
    {
        var kira = await data.SpecialistAsync();
        var salt = await data.Substances.IngredientAsync("Salt");
        var code = Assert.Single(await data.PrintedCodesAsync(salt));
        await data.Substances.ArchivedAsync(salt);

        using var response = await data.ReadCardAsync(kira, code);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
