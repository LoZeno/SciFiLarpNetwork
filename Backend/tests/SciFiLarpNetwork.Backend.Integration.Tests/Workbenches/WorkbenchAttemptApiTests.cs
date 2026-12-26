using System.Net;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Workbenches.WorkbenchTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Workbenches;

/// <summary>Attempts at the biochemistry lab: their wait, their outcomes and the cards they use up (WEBFORM-23).</summary>
[Collection("Workbenches database")]
public sealed class WorkbenchAttemptApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly Guid RequestId = new("5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01");
    private static readonly ErrorSnapshot Stopped = new(HttpStatusCode.Gone, "errors.workbenchAttemptStopped");
    private static readonly ErrorSnapshot BenchCardUsedUp = new(HttpStatusCode.Conflict, "errors.benchCardUsedUp");
    private static readonly ErrorSnapshot NotWarned = new(HttpStatusCode.Conflict, "errors.failureNowUsesUpCards");
    private static readonly ErrorSnapshot TooMany = new(HttpStatusCode.TooManyRequests, "errors.tooManyWorkbenchAttempts");

    private readonly WorkbenchTestData data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData(SubstanceRole.Toxin, "toxin")]
    [InlineData(SubstanceRole.Drug, "drug")]
    public async Task SuccessShowsTheProduct(SubstanceRole role, string roleName)
    {
        var kira = await data.SpecialistAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(await data.RecipeAsync(role: role)));
        factory.Clock.Advance(DefaultWait);

        using var response = await data.AskAsync(kira, attemptId);

        var product = Assert.Single((await ReadAsync(response)).Entities()).GetProperty("properties");
        Assert.Equal(("Venom", "Type of Venom", roleName, "A clear liquid.", "Heals two wounds.", "ingestion", 3, "2027-05-01"),
            (product.GetProperty("name").GetString(), product.GetProperty("typeName").GetString(),
                product.GetProperty("role").GetString(), product.GetProperty("description").GetString(),
                product.GetProperty("effect").GetString(), product.GetProperty("useMode").GetString(),
                product.GetProperty("efficacy").GetInt32(), product.GetProperty("expiresOn").GetString()));
    }

    [Fact]
    public async Task SuccessHidesTheCostAndTheRarity()
    {
        var kira = await data.SpecialistAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(await data.RecipeAsync()));
        factory.Clock.Advance(DefaultWait);

        using var response = await data.AskAsync(kira, attemptId);

        var product = Assert.Single((await ReadAsync(response)).Entities()).GetProperty("properties");
        Assert.DoesNotContain(product.EnumerateObject(), property =>
            property.Name.Contains("cost", StringComparison.OrdinalIgnoreCase)
            || property.Name.Contains("rarity", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task SuccessGivesAPickupCodeOfSixCharacters()
    {
        var kira = await data.SpecialistAsync();

        Assert.Matches("^[23456789ABCDEFGHJKMNPQRSTUVWXYZ]{6}$", await data.MadeAsync(kira, await data.RecipeAsync()));
    }

    [Fact]
    public async Task SuccessUsesUpEveryCard()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        await OutcomeOfAsync(kira, cards);

        Assert.Equal([false, false], await data.AreActiveAsync(cards));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    public async Task AnotherQuantityMakesNothing(int quantity)
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync(quantity: 2);

        Assert.Equal("nothingMade", await OutcomeOfAsync(kira, await data.CardsAsync(recipe.Ingredient, quantity)));
    }

    [Fact]
    public async Task MedicineRecipeMakesNothingHere()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync(role: SubstanceRole.Medicine);

        Assert.Equal("nothingMade", await OutcomeOfAsync(kira, await data.CardsForAsync(recipe)));
    }

    [Fact]
    public async Task ArchivedProductCannotBeMade()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync();
        await data.Substances.ArchivedAsync(recipe.Product);

        Assert.Equal("nothingMade", await OutcomeOfAsync(kira, await data.CardsForAsync(recipe)));
    }

    [Fact]
    public async Task CardsOfAnArchivedIngredientWork()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync();
        var cards = await data.CardsForAsync(recipe);
        await data.Substances.ArchivedAsync(recipe.Ingredient);

        Assert.Equal("made", await OutcomeOfAsync(kira, cards));
    }

    [Theory]
    [InlineData(1, 2, "beyondSkill")]
    [InlineData(2, 2, "made")]
    [InlineData(3, 2, "made")]
    public async Task LevelDecidesWhatACharacterCanMake(int characterLevel, int recipeLevel, string outcome)
    {
        var kira = await data.SpecialistAsync(characterLevel);
        var recipe = await data.RecipeAsync(level: recipeLevel);

        Assert.Equal(outcome, await OutcomeOfAsync(kira, await data.CardsForAsync(recipe)));
    }

    [Fact]
    public async Task ImprovementCountsWhenTheLabIsOpenToEveryone()
    {
        var kira = await data.Characters.SignedInAsync();
        await data.GameFlags.BuySkillAsync(kira.Summary.CharacterId, GameFlag.ImprovesBiochemistry);
        await data.GameFlags.SaveOpenToEveryoneAsync(0, OpenToEveryone.Default with { BiochemistryLab = true });
        var recipe = await data.RecipeAsync(level: 1);

        Assert.Equal("made", await OutcomeOfAsync(kira, await data.CardsForAsync(recipe)));
    }

    [Fact]
    public async Task ResultBeyondTheSkillDoesNotNameTheProduct()
    {
        var kira = await data.SpecialistAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(await data.RecipeAsync(level: 1)));
        factory.Clock.Advance(DefaultWait);

        using var response = await data.AskAsync(kira, attemptId);

        Assert.DoesNotContain("Venom", await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task MixBeyondTheSkillUsesUpNothingEvenWithTheSwitchOn()
    {
        var kira = await data.SpecialistAsync();
        await data.SaveFailureUsesUpAsync(true);
        var cards = await data.CardsForAsync(await data.RecipeAsync(level: 1));

        Assert.Equal("beyondSkill", await OutcomeOfAsync(kira, cards));
        Assert.Equal([true, true], await data.AreActiveAsync(cards));
    }

    [Theory]
    [InlineData(false, "nothingMade")]
    [InlineData(true, "nothingMadeUsedUp")]
    public async Task FailureUsesUpTheCardsOnlyWithTheSwitchOn(bool usesUp, string outcome)
    {
        var kira = await data.SpecialistAsync();
        await data.SaveFailureUsesUpAsync(usesUp);
        var cards = await data.CardsAsync(await data.Substances.IngredientAsync("Salt"), 1);

        Assert.Equal(outcome, await OutcomeOfAsync(kira, cards));
        Assert.Equal([!usesUp], await data.AreActiveAsync(cards));
    }

    [Theory]
    [InlineData(true, "nothingMadeUsedUp")]
    [InlineData(false, "nothingMade")]
    public async Task ChangedFailureSwitchLeavesARunningAttemptAlone(bool wasOn, string outcome)
    {
        var kira = await data.SpecialistAsync();
        await data.SaveFailureUsesUpAsync(wasOn);
        var attemptId = await data.StartedAsync(kira, await data.CardsAsync(await data.Substances.IngredientAsync("Salt"), 1));
        await data.SaveFailureUsesUpAsync(!wasOn, version: 1);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal(outcome, await data.OutcomeAsync(kira, attemptId));
    }

    [Fact]
    public async Task ChangedWaitTimeLeavesARunningAttemptAlone()
    {
        var kira = await data.SpecialistAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(await data.RecipeAsync()));
        await data.SaveWaitAsync(600);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal("made", await data.OutcomeAsync(kira, attemptId));
    }

    [Fact]
    public async Task EditedQuantityLeavesARunningAttemptAlone()
    {
        var kira = await data.SpecialistAsync();
        await data.SaveFailureUsesUpAsync(true);
        var recipe = await data.RecipeAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(recipe));
        Assert.NotNull((await data.Substances.Substances.ChangeIngredientQuantityAsync(
            recipe.Product.SubstanceId, recipe.Product.Version, recipe.Ingredient.SubstanceId, 9, Token)).Value);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal("made", await data.OutcomeAsync(kira, attemptId));
    }

    [Fact]
    public async Task EditedLevelLeavesARunningAttemptAlone()
    {
        var kira = await data.SpecialistAsync();
        await data.SaveFailureUsesUpAsync(true);
        var recipe = await data.RecipeAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(recipe));
        var product = recipe.Product;
        var edited = DefinitionOf(product) with { RecipeLevel = 50 };
        Assert.NotNull((await data.Substances.Substances.UpdateSubstanceAsync(
            product.SubstanceId, product.Version, edited, Token)).Value);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal("made", await data.OutcomeAsync(kira, attemptId));
    }

    [Fact]
    public async Task ProductArchivedDuringTheWaitUsesUpNothingEvenWithTheSwitchOn()
    {
        var kira = await data.SpecialistAsync();
        await data.SaveFailureUsesUpAsync(true);
        var recipe = await data.RecipeAsync();
        var cards = await data.CardsForAsync(recipe);
        var attemptId = await data.StartedAsync(kira, cards);
        await data.Substances.ArchivedAsync(recipe.Product);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal("nothingMade", await data.OutcomeAsync(kira, attemptId));
        Assert.Equal([true, true], await data.AreActiveAsync(cards));
    }

    [Fact]
    public async Task CardUsedUpDuringTheWaitIsNamedAndNothingElseIsUsedUp()
    {
        var kira = await data.SpecialistAsync();
        await data.SaveFailureUsesUpAsync(true);
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        var attemptId = await data.StartedAsync(kira, cards);
        await data.UseUpAsync(cards[0]);
        factory.Clock.Advance(DefaultWait);

        using var response = await data.AskAsync(kira, attemptId);

        Assert.Equal((BenchCardUsedUp, cards[0]), (await ErrorAsync(response), Assert.Single(await NamedCardsAsync(response))));
        Assert.Equal([false, true], await data.AreActiveAsync(cards));
    }

    [Fact]
    public async Task UsedUpCardMakesNoProduct()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        var attemptId = await data.StartedAsync(kira, cards);
        await data.UseUpAsync(cards[0]);
        factory.Clock.Advance(DefaultWait);
        using var response = await data.AskAsync(kira, attemptId);

        Assert.Empty((await data.ProductsAsync("?all=true")).Entities());
    }

    [Fact]
    public async Task MakeWithAUsedUpCardIsRefusedAtOnceAndNamesIt()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        await data.UseUpAsync(cards[1]);

        using var response = await data.StartAsync(kira, cards);

        Assert.Equal((BenchCardUsedUp, cards[1]), (await ErrorAsync(response), Assert.Single(await NamedCardsAsync(response))));
    }

    [Fact]
    public async Task MakeWithAUsedUpCardLeavesTheRunningAttemptAlone()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync();
        var running = await data.StartedAsync(kira, await data.CardsForAsync(recipe));
        var usedUp = await data.CardsForAsync(recipe);
        await data.UseUpAsync(usedUp[0]);
        using var refused = await data.StartAsync(kira, usedUp);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal("made", await data.OutcomeAsync(kira, running));
    }

    [Fact]
    public async Task MakeIsRefusedWhenFailuresUseUpCardsAndThePlayerWasNotWarned()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        await data.SaveFailureUsesUpAsync(true);

        using var response = await data.StartAsync(kira, cards, sawFailureWarning: false);

        Assert.Equal(NotWarned, await ErrorAsync(response));
    }

    [Fact]
    public async Task MakeRefusedForTheMissingWarningLeavesTheRunningAttemptAlone()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync();
        var running = await data.StartedAsync(kira, await data.CardsForAsync(recipe));
        await data.SaveFailureUsesUpAsync(true);
        using var refused = await data.StartAsync(kira, await data.CardsForAsync(recipe), sawFailureWarning: false);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal("made", await data.OutcomeAsync(kira, running));
    }

    [Fact]
    public async Task RepeatedMakeReturnsItsAttemptEvenWhenTheSwitchWasTurnedOnSince()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        using var first = await data.StartAsync(kira, cards, RequestId, sawFailureWarning: false);
        await data.SaveFailureUsesUpAsync(true);

        using var repeated = await data.StartAsync(kira, cards, RequestId, sawFailureWarning: false);

        Assert.Equal(await IdentityAsync(first), await IdentityAsync(repeated));
    }

    [Fact]
    public async Task MakeWithAUsedUpCardDoesNotCountAsAStart()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsAsync(await data.Substances.IngredientAsync("Salt"), 2);
        await data.UseUpAsync(cards[0]);
        for (var index = 0; index < 10; index++)
        {
            using var refused = await data.StartAsync(kira, cards);
        }

        using var response = await data.StartAsync(kira, [cards[1]]);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task TwoSimultaneousAttemptsOnTheSameCardsMakeOneProduct()
    {
        await data.GameFlags.SaveOpenToEveryoneAsync(0, OpenToEveryone.Default with { BiochemistryLab = true });
        var kira = await data.Characters.SignedInAsync();
        var zed = await data.Characters.SignedInAsync("Zed", "zed");
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        var first = await data.StartedAsync(kira, cards);
        var second = await data.StartedAsync(zed, cards);
        factory.Clock.Advance(DefaultWait);
        ErrorSnapshot? overtaken = null;
        string? winner = null;
        factory.NextCommit.ArmBeforeSaveOf<WorkbenchAttemptCompleted>(async () => winner = await data.OutcomeAsync(zed, second));

        using (var response = await data.AskAsync(kira, first))
        {
            overtaken = await ErrorAsync(response);
        }

        Assert.Equal(("made", BenchCardUsedUp, 1),
            (winner, overtaken, (await data.ProductsAsync("?all=true")).Entities().Length));
    }

    [Fact]
    public async Task StartAnswersWithTheWholeWaitAndNothingOfTheResult()
    {
        var kira = await data.SpecialistAsync();

        using var response = await data.StartAsync(kira, await data.CardsForAsync(await data.RecipeAsync()));

        Assert.Equal(["attemptId", "secondsLeft", "startedAtUtc"],
            (await ReadAsync(response)).Root.GetProperty("properties").EnumerateObject()
                .Where(property => property.Value.ValueKind != JsonValueKind.Null)
                .Select(property => property.Name).Order());
    }

    [Fact]
    public async Task AskingTooEarlyReturnsTheSecondsLeft()
    {
        var kira = await data.SpecialistAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(await data.RecipeAsync()));
        factory.Clock.Advance(TimeSpan.FromSeconds(35));

        using var response = await data.AskAsync(kira, attemptId);

        Assert.InRange((await ReadAsync(response)).Property("secondsLeft").GetInt32(), 1, 10);
    }

    [Fact]
    public async Task AskingTooEarlyChangesNothing()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        var attemptId = await data.StartedAsync(kira, cards);
        using var early = await data.AskAsync(kira, attemptId);

        Assert.Equal([true, true], await data.AreActiveAsync(cards));
    }

    [Fact]
    public async Task WaitOfZeroGivesTheResultAtOnce()
    {
        var kira = await data.SpecialistAsync();
        await data.SaveWaitAsync(0);
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(await data.RecipeAsync()));

        Assert.Equal("made", await data.OutcomeAsync(kira, attemptId));
    }

    [Fact]
    public async Task CompletedAttemptGivesTheSameAnswerAgain()
    {
        var kira = await data.SpecialistAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(await data.RecipeAsync()));
        factory.Clock.Advance(DefaultWait);
        using var first = await data.AskAsync(kira, attemptId);
        factory.Clock.Advance(TimeSpan.FromMinutes(10));

        using var again = await data.AskAsync(kira, attemptId);

        Assert.Equal(await first.Content.ReadAsStringAsync(Token), await again.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task TwoSimultaneousRequestsForAResultMakeOneProduct()
    {
        var kira = await data.SpecialistAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(await data.RecipeAsync()));
        factory.Clock.Advance(DefaultWait);
        factory.NextCommit.ArmBeforeSaveOf<WorkbenchAttemptCompleted>(() => data.OutcomeAsync(kira, attemptId));

        Assert.Equal(("made", 1),
            (await data.OutcomeAsync(kira, attemptId), (await data.ProductsAsync("?all=true")).Entities().Length));
    }

    [Fact]
    public async Task NewAttemptStopsTheRunningOne()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync();
        var first = await data.StartedAsync(kira, await data.CardsForAsync(recipe));
        await data.StartedAsync(kira, await data.CardsForAsync(recipe));
        factory.Clock.Advance(DefaultWait);

        using var response = await data.AskAsync(kira, first);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Fact]
    public async Task AttemptOnASecondDeviceStopsTheFirst()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync();
        var first = await data.StartedAsync(kira, await data.CardsForAsync(recipe));
        await data.StartedAsync(await data.Characters.SignedInAgainAsync(kira), await data.CardsForAsync(recipe));
        factory.Clock.Advance(DefaultWait);

        using var response = await data.AskAsync(kira, first);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Fact]
    public async Task OfTwoOverlappingStartsTheSecondReplacesTheFirst()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync();
        var cards = await data.CardsForAsync(recipe);
        var others = await data.CardsForAsync(recipe);
        Guid meanwhile = default;
        factory.NextCommit.ArmBeforeSaveOf<WorkbenchAttemptStarted>(
            async () => meanwhile = await data.StartedAsync(kira, others));

        var last = await data.StartedAsync(kira, cards);

        using var replaced = await data.AskAsync(kira, meanwhile);
        using var running = await data.AskAsync(kira, last);
        Assert.Equal((Stopped, HttpStatusCode.OK), (await ErrorAsync(replaced), running.StatusCode));
    }

    [Fact]
    public async Task LeavingTheBenchStopsTheAttemptAndUsesUpNothing()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        var attemptId = await data.StartedAsync(kira, cards);
        using var left = await data.LeaveAsync(kira, attemptId);
        factory.Clock.Advance(DefaultWait);

        using var response = await data.AskAsync(kira, attemptId);

        Assert.Equal((HttpStatusCode.NoContent, Stopped), (left.StatusCode, await ErrorAsync(response)));
        Assert.Equal([true, true], await data.AreActiveAsync(cards));
    }

    [Fact]
    public async Task ResultCanBeAskedForUntilFiveMinutesAfterTheWait()
    {
        var kira = await data.SpecialistAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(await data.RecipeAsync()));
        factory.Clock.Advance(DefaultWait + TimeSpan.FromMinutes(5) - TimeSpan.FromSeconds(20));

        Assert.Equal("made", await data.OutcomeAsync(kira, attemptId));
    }

    [Fact]
    public async Task AbandonedAttemptExpiresAndUsesUpNothing()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        var attemptId = await data.StartedAsync(kira, cards);
        factory.Clock.Advance(DefaultWait + TimeSpan.FromMinutes(5));

        using var response = await data.AskAsync(kira, attemptId);

        Assert.Equal(Stopped, await ErrorAsync(response));
        Assert.Equal([true, true], await data.AreActiveAsync(cards));
    }

    [Fact]
    public async Task AttemptOfAnotherCharacterCannotBeFinished()
    {
        await data.GameFlags.SaveOpenToEveryoneAsync(0, OpenToEveryone.Default with { BiochemistryLab = true });
        var kira = await data.Characters.SignedInAsync();
        var zed = await data.Characters.SignedInAsync("Zed", "zed");
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(await data.RecipeAsync()));
        factory.Clock.Advance(DefaultWait);

        using var response = await data.AskAsync(zed, attemptId);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Theory]
    [InlineData(45)]
    [InlineData(0)]
    public async Task EleventhStartWithinAMinuteIsRefused(int waitSeconds)
    {
        var kira = await data.SpecialistAsync();
        await data.SaveWaitAsync(waitSeconds);
        var cards = await data.CardsAsync(await data.Substances.IngredientAsync("Salt"), 1);
        await StartManyAsync(kira, cards, 10);

        using var response = await data.StartAsync(kira, cards);

        Assert.Equal((TooMany, true), (await ErrorAsync(response), response.Headers.RetryAfter?.Delta > TimeSpan.Zero));
    }

    [Fact]
    public async Task StartWorksAgainOnceTheMinuteHasPassed()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsAsync(await data.Substances.IngredientAsync("Salt"), 1);
        await StartManyAsync(kira, cards, 10);
        factory.Clock.Advance(TimeSpan.FromMinutes(1));

        using var response = await data.StartAsync(kira, cards);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task RepeatedMakeReturnsTheSameAttemptAndStartTime()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        using var first = await data.StartAsync(kira, cards, RequestId);
        factory.Clock.Advance(TimeSpan.FromSeconds(5));

        using var repeated = await data.StartAsync(kira, cards, RequestId);

        Assert.Equal(await IdentityAsync(first), await IdentityAsync(repeated));
    }

    [Fact]
    public async Task RepeatedMakeStopsNothing()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        var attemptId = await data.StartedAsync(kira, cards, RequestId);
        using var repeated = await data.StartAsync(kira, cards, RequestId);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal("made", await data.OutcomeAsync(kira, attemptId));
    }

    [Fact]
    public async Task RepeatedMakeUsesUpNoStart()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsAsync(await data.Substances.IngredientAsync("Salt"), 1);
        for (var copy = 0; copy < 5; copy++)
        {
            using var repeated = await data.StartAsync(kira, cards, RequestId);
        }

        await StartManyAsync(kira, cards, 8);

        using var tenth = await data.StartAsync(kira, cards);

        Assert.Equal(HttpStatusCode.Created, tenth.StatusCode);
    }

    [Fact]
    public async Task RepeatedMakeAfterTheResultReturnsTheAttempt()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        var attemptId = await data.StartedAsync(kira, cards, RequestId);
        factory.Clock.Advance(DefaultWait);
        await data.OutcomeAsync(kira, attemptId);

        Assert.Equal(attemptId, await data.StartedAsync(kira, cards, RequestId));
    }

    [Fact]
    public async Task TwoOverlappingCopiesOfOneMakeReturnTheSameAttempt()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        Guid copy = default;
        factory.NextCommit.ArmBeforeSaveOf<WorkbenchAttemptStarted>(
            async () => copy = await data.StartedAsync(kira, cards, RequestId));

        Assert.Equal(await data.StartedAsync(kira, cards, RequestId), copy);
    }

    [Fact]
    public async Task SameRequestIdWithOtherCardsIsRefused()
    {
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForAsync(await data.RecipeAsync());
        await data.StartedAsync(kira, cards, RequestId);

        using var response = await data.StartAsync(kira, [cards[0]], RequestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestIdInUse"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ClosingALostStartNamesItsAttempt()
    {
        var kira = await data.SpecialistAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(await data.RecipeAsync()), RequestId);

        using var response = await CloseStartAsync(kira);

        Assert.Equal(attemptId, (await ReadAsync(response)).Property("attemptId").GetGuid());
    }

    [Fact]
    public async Task LateCopyOfAClosedStartStartsNothing()
    {
        var kira = await data.SpecialistAsync();
        using var closed = await CloseStartAsync(kira);

        using var response = await data.StartAsync(kira, await data.CardsForAsync(await data.RecipeAsync()), RequestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestCancelled"), await ErrorAsync(response));
    }

    [Fact]
    public async Task EmptyBenchIsRefused()
    {
        var kira = await data.SpecialistAsync();

        using var response = await data.StartAsync(kira, []);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task CardListedTwiceIsRefused()
    {
        var kira = await data.SpecialistAsync();
        var card = (await data.CardsForAsync(await data.RecipeAsync()))[0];

        using var response = await data.StartAsync(kira, [card, card]);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.cardAlreadyOnBench"), await ErrorAsync(response));
    }

    [Fact]
    public async Task IdentifiersOfIngredientsAreNotCards()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync(quantity: 1);

        using var response = await data.StartAsync(kira, [recipe.Ingredient.SubstanceId]);

        Assert.Equal("errors.codeNotRecognized", (await ErrorAsync(response)).Code);
    }

    [Fact]
    public async Task ProductCardsAreNotInputs()
    {
        var kira = await data.SpecialistAsync();
        var recipe = await data.RecipeAsync();

        using var response = await data.StartAsync(kira, await data.CardsAsync(recipe.Product, 1));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.wrongCardKind"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SuccessIsRecordedWithItsProduct()
    {
        var kira = await data.SpecialistAsync(level: 2);
        var recipe = await data.RecipeAsync(level: 1);
        var cards = await data.CardsForAsync(recipe);
        await OutcomeOfAsync(kira, cards);

        var events = await EventsAsync();
        var started = Assert.Single(events.OfType<WorkbenchAttemptStarted>());
        var completed = Assert.Single(events.OfType<WorkbenchAttemptCompleted>());
        var made = Assert.Single(events.OfType<WorkbenchProductMade>());
        Assert.Equal(
            (kira.Summary.CharacterId, Workbench.BiochemistryLab, 1, 2, WorkbenchOutcome.Made, (Guid?)made.ProductId,
                recipe.Product.SubstanceId),
            (started.CharacterId, started.Workbench, started.RecipeLevel, started.CharacterLevel, completed.Outcome,
                completed.ProductId, made.SubjectId));
        Assert.Equal(cards, started.CardIds);
    }

    private static SubstanceDefinition DefinitionOf(
        SubstanceSummary substance) =>
        new(substance.Name, substance.SubstanceTypeId, substance.RarityId, substance.Description, substance.Effect,
            substance.Cost, substance.ExpiresOn, substance.UseMode, substance.Efficacy, substance.RecipeLevel);

    private async Task<string?> OutcomeOfAsync(SignedInCharacter character, Guid[] cards)
    {
        var attemptId = await data.StartedAsync(character, cards);
        factory.Clock.Advance(DefaultWait);
        return await data.OutcomeAsync(character, attemptId);
    }

    private async Task StartManyAsync(SignedInCharacter character, Guid[] cards, int count)
    {
        for (var index = 0; index < count; index++)
        {
            await data.StartedAsync(character, cards);
        }
    }

    private Task<HttpResponseMessage> CloseStartAsync(SignedInCharacter character) =>
        data.Characters.SendAsync(character, HttpMethod.Post, $"{data.ScreenPath}/closed-requests", new { requestId = RequestId });

    private async Task<object[]> EventsAsync()
    {
        await using var query = factory.Services.GetRequiredService<IDocumentStore>().QuerySession();
        return [.. (await query.Events.QueryAllRawEvents().ToListAsync(Token)).Select(stored => stored.Data)];
    }

    private static async Task<Guid[]> NamedCardsAsync(HttpResponseMessage response) =>
        [.. (await ReadAsync(response)).Property("errors").GetProperty("cardIds").EnumerateArray().Select(id => id.GetGuid())];

    private static async Task<(Guid AttemptId, DateTimeOffset StartedAtUtc)> IdentityAsync(HttpResponseMessage response)
    {
        var body = await ReadAsync(response);
        return (body.Property("attemptId").GetGuid(), body.Property("startedAtUtc").GetDateTimeOffset());
    }
}
