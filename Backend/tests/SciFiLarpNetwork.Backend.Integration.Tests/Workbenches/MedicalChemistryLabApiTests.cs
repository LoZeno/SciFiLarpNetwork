using System.Net;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Workbenches.WorkbenchTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Workbenches;

/// <summary>
/// What sets the medical chemistry lab apart, and what it shares with the biochemistry lab (WEBFORM-24). The rules that
/// are the same at every workbench are tested in <see cref="EveryLabApiTests"/> and at the biochemistry lab.
/// </summary>
[Collection("Workbenches database")]
public sealed class MedicalChemistryLabApiTests : IAsyncLifetime
{
    private static readonly Guid RequestId = new("5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01");
    private static readonly ErrorSnapshot Stopped = new(HttpStatusCode.Gone, "errors.workbenchAttemptStopped");
    private static readonly ErrorSnapshot TooMany = new(HttpStatusCode.TooManyRequests, "errors.tooManyWorkbenchAttempts");

    private readonly AdministratorAuthenticationFactory factory;
    private readonly WorkbenchTestData data;
    private readonly WorkbenchTestData biochemistry;

    public MedicalChemistryLabApiTests(AdministratorAuthenticationFactory factory)
    {
        this.factory = factory;
        data = new WorkbenchTestData(factory, TestedLab.MedicalChemistry);
        biochemistry = data.At(TestedLab.Biochemistry);
    }

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SuccessShowsTheMedicine()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync("Medigel", SubstanceRole.Medicine);
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(recipe));
        factory.Clock.Advance(DefaultWait);

        using var response = await data.AskAsync(kira, attemptId);

        var product = Assert.Single((await ReadAsync(response)).Entities()).GetProperty("properties");
        Assert.Equal(("Medigel", "medicine", "A clear liquid."),
            (product.GetProperty("name").GetString(), product.GetProperty("role").GetString(),
                product.GetProperty("description").GetString()));
    }

    [Theory]
    [InlineData(SubstanceRole.Toxin)]
    [InlineData(SubstanceRole.Drug)]
    public async Task RecipeOfTheBiochemistryLabMakesNothingHere(SubstanceRole role)
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync(role: role);

        Assert.Equal("nothingMade", await data.OutcomeOfAsync(kira, await data.CardsForAsync(recipe)));
    }

    [Theory]
    [InlineData(1, "beyondSkill")]
    [InlineData(2, "made")]
    public async Task ImprovesMedicalChemistryDecidesWhatACharacterCanMake(int characterLevel, string outcome)
    {
        var kira = await data.SpecialistAsync(characterLevel);
        var recipe = await data.RecipeAsync("Medigel", SubstanceRole.Medicine, level: 2);

        Assert.Equal(outcome, await data.OutcomeOfAsync(kira, await data.CardsForAsync(recipe)));
    }

    [Fact]
    public async Task FailureSwitchOfTheBiochemistryLabUsesUpNothingHere()
    {
        var kira = await data.SpecialistAsync();
        await biochemistry.SaveFailureUsesUpAsync(true);
        var cards = await data.CardsAsync(await data.Substances.IngredientAsync("Salt"), 1);

        Assert.Equal("nothingMade", await data.OutcomeOfAsync(kira, cards));
    }

    [Fact]
    public async Task WaitIsTheOneOfTheLab()
    {
        var kira = await data.SpecialistAsync();
        await data.SaveWaitAsync(90);

        using var response = await data.StartAsync(kira, await data.CardsForAsync(await data.RecipeAsync()));

        Assert.Equal(90, (await ReadAsync(response)).Property("secondsLeft").GetInt32());
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task NewAttemptAtOneLabStopsTheRunningOneAtTheOther(bool startsHere)
    {
        var kira = await WithBothLabsAsync();
        var (first, second) = startsHere ? (data, biochemistry) : (biochemistry, data);
        var salt = await data.Substances.IngredientAsync("Salt");
        var running = await first.StartedAsync(kira, await data.CardsAsync(salt, 1));
        await second.StartedAsync(kira, await data.CardsAsync(salt, 1));
        factory.Clock.Advance(DefaultWait);

        using var response = await first.AskAsync(kira, running);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Fact]
    public async Task StartsAtBothLabsCountTowardsOneLimit()
    {
        var kira = await WithBothLabsAsync();
        var cards = await data.CardsAsync(await data.Substances.IngredientAsync("Salt"), 1);
        for (var pair = 0; pair < 5; pair++)
        {
            await data.StartedAsync(kira, cards);
            await biochemistry.StartedAsync(kira, cards);
        }

        using var response = await data.StartAsync(kira, cards);

        Assert.Equal(TooMany, await ErrorAsync(response));
    }

    [Fact]
    public async Task RepeatedMakeReturnsTheSameAttempt()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync("Medigel", SubstanceRole.Medicine));
        var attemptId = await data.StartedAsync(kira, cards, RequestId);

        Assert.Equal(attemptId, await data.StartedAsync(kira, cards, RequestId));
    }

    [Fact]
    public async Task AttemptCannotBeFinishedAtTheOtherLab()
    {
        var kira = await WithBothLabsAsync();
        var recipe = await data.RecipeAsync("Medigel", SubstanceRole.Medicine);
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(recipe));
        factory.Clock.Advance(DefaultWait);

        using var response = await biochemistry.AskAsync(kira, attemptId);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Fact]
    public async Task MedicineWaitsAmongTheWorkbenchProducts()
    {
        var kira = await data.SpecialistAsync();
        var code = await data.MadeAsync(kira, await data.RecipeAsync("Medigel", SubstanceRole.Medicine));

        var product = Assert.Single((await data.ProductsAsync()).Entities()).GetProperty("properties");

        Assert.Equal(("medicalChemistryLab", "Medigel", code, "waiting"),
            (product.GetProperty("workbench").GetString(), product.GetProperty("productName").GetString(),
                product.GetProperty("pickupCode").GetString(), product.GetProperty("state").GetString()));
    }

    [Fact]
    public async Task MyProductsNamesTheLab()
    {
        var kira = await data.SpecialistAsync();
        await data.MadeAsync(kira, await data.RecipeAsync("Medigel", SubstanceRole.Medicine));

        using var response = await data.Characters.SendAsync(kira, HttpMethod.Get, MyProductsPath);

        Assert.Equal("medicalChemistryLab", Assert.Single((await ReadAsync(response)).Entities())
            .GetProperty("properties").GetProperty("workbench").GetString());
    }

    private async Task<SignedInCharacter> WithBothLabsAsync()
    {
        var character = await data.Characters.SignedInAsync();
        await data.GameFlags.SaveOpenToEveryoneAsync(
            0, OpenToEveryone.Default with { MedicalChemistryLab = true, BiochemistryLab = true });
        return character;
    }
}
