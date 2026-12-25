using System.Net;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Copies;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.Items;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Workbenches;

/// <summary>Who may use the biochemistry lab, and which cards go on its bench (WEBFORM-23).</summary>
[Collection("Workbenches database")]
public sealed class WorkbenchCardsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string Relation = "urn:scifilarnetwork:rels:biochemistry-lab";
    private const string SomeAttempt = "attempts/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01";

    private static readonly ErrorSnapshot SkillRequired = new(HttpStatusCode.Forbidden, "errors.characterSkillRequired");

    private readonly WorkbenchTestData data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task HomeOffersTheLabToABiochemist()
    {
        var kira = await data.BiochemistAsync();

        using var session = await data.Characters.SendAsync(kira, HttpMethod.Get, "/local/api/v1/device/character-session");

        Assert.Equal(WorkbenchTestData.ScreenPath, (await ReadAsync(session)).LinkHref(Relation));
    }

    [Theory]
    [InlineData("GET", "")]
    [InlineData("POST", "/cards")]
    [InlineData("POST", "/attempts")]
    [InlineData("POST", $"/{SomeAttempt}/result")]
    [InlineData("DELETE", $"/{SomeAttempt}")]
    [InlineData("POST", "/closed-requests")]
    public async Task CharacterWithoutAccessIsRefused(string method, string path)
    {
        var kira = await data.Characters.SignedInAsync();

        using var response = await data.Characters.SendAsync(kira, new HttpMethod(method), $"{WorkbenchTestData.ScreenPath}{path}",
            path switch
            {
                "/cards" => new { code = "X" },
                "/attempts" => new { requestId = Guid.NewGuid(), cardIds = new[] { Guid.NewGuid() }, sawFailureWarning = false },
                "/closed-requests" => new { requestId = Guid.NewGuid() },
                _ => null
            });

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Fact]
    public async Task ImprovementAloneGivesNoAccess()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.GameFlags.BuySkillAsync(kira.Summary.CharacterId, GameFlag.ImprovesBiochemistry);

        using var response = await data.Characters.SendAsync(kira, HttpMethod.Get, WorkbenchTestData.ScreenPath);

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Fact]
    public async Task OpenToEveryoneOpensTheLab()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.GameFlags.SaveOpenToEveryoneAsync(0, OpenToEveryone.Default with { BiochemistryLab = true });

        using var response = await data.Characters.SendAsync(kira, HttpMethod.Get, WorkbenchTestData.ScreenPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task UnknownWorkbenchIsNotFound()
    {
        var kira = await data.BiochemistAsync();

        using var response = await data.Characters.SendAsync(kira, HttpMethod.Get, "/local/api/v1/device/workbenches/kitchen");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task ScreenSaysWhetherAFailureUsesUpTheCards(bool usesUp)
    {
        var kira = await data.BiochemistAsync();
        await data.SaveFailureUsesUpAsync(usesUp);

        using var response = await data.Characters.SendAsync(kira, HttpMethod.Get, WorkbenchTestData.ScreenPath);

        Assert.Equal(usesUp, (await ReadAsync(response)).Property("failureUsesUpCards").GetBoolean());
    }

    [Fact]
    public async Task ScannedCardShowsItsIngredient()
    {
        var kira = await data.BiochemistAsync();
        var code = Assert.Single(await data.PrintedCodesAsync(await data.Substances.IngredientAsync("Salt")));

        using var response = await data.ReadCardAsync(kira, code);

        var card = await ReadAsync(response);
        Assert.Equal((Guid.Parse(code), "Salt"), (card.Property("cardId").GetGuid(), card.Property("name").GetString()));
    }

    [Fact]
    public async Task TypedCodeIsTheSameCard()
    {
        var kira = await data.BiochemistAsync();
        var code = Assert.Single(await data.PrintedCodesAsync(await data.Substances.IngredientAsync("Salt")));
        var typed = await PrintedCodes.OfAsync(factory, code);

        using var response = await data.ReadCardAsync(kira, typed);

        Assert.Equal(Guid.Parse(code), (await ReadAsync(response)).Property("cardId").GetGuid());
    }

    [Fact]
    public async Task CardScannedTwiceIsRefused()
    {
        var kira = await data.BiochemistAsync();
        var code = Assert.Single(await data.PrintedCodesAsync(await data.Substances.IngredientAsync("Salt")));

        using var response = await data.ReadCardAsync(kira, code, Guid.Parse(code));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.cardAlreadyOnBench"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UsedUpCardIsRefused()
    {
        var kira = await data.BiochemistAsync();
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
        var kira = await data.BiochemistAsync();
        var code = Assert.Single(await data.PrintedCodesAsync(await data.Substances.SubstanceAsync("Stim", role)));

        using var response = await data.ReadCardAsync(kira, code);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.wrongCardKind"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ItemCardIsRefused()
    {
        var kira = await data.BiochemistAsync();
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
        var kira = await data.BiochemistAsync();

        using var response = await data.ReadCardAsync(kira, code);

        Assert.Equal("errors.codeNotRecognized", (await ErrorAsync(response)).Code);
    }

    [Fact]
    public async Task CardPastItsExpiryDateIsAccepted()
    {
        var kira = await data.BiochemistAsync();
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
        var kira = await data.BiochemistAsync();
        var salt = await data.Substances.IngredientAsync("Salt");
        var code = Assert.Single(await data.PrintedCodesAsync(salt));
        await data.Substances.ArchivedAsync(salt);

        using var response = await data.ReadCardAsync(kira, code);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
