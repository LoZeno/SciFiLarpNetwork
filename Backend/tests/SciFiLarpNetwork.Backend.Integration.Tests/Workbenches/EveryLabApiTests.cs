using System.Net;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Workbenches.WorkbenchTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Workbenches;

/// <summary>Who may use each lab, what the labs share, and that each lab follows its own settings (WEBFORM-23 to WEBFORM-25).</summary>
[Collection("Workbenches database")]
public sealed class EveryLabApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string SomeAttempt = "attempts/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01";

    private static readonly Guid RequestId = new("5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01");
    private static readonly ErrorSnapshot Stopped = new(HttpStatusCode.Gone, "errors.workbenchAttemptStopped");
    private static readonly ErrorSnapshot TooMany = new(HttpStatusCode.TooManyRequests, "errors.tooManyWorkbenchAttempts");
    private static readonly ErrorSnapshot SkillRequired = new(HttpStatusCode.Forbidden, "errors.characterSkillRequired");

    public static TheoryData<Workbench> Labs { get; } = [.. Enum.GetValues<Workbench>()];

    public static MatrixTheoryData<Workbench, string> LabRequests { get; } = new(
        Enum.GetValues<Workbench>(),
        [
            "GET ", "POST /cards", "POST /attempts", $"POST /{SomeAttempt}/result", $"DELETE /{SomeAttempt}",
            "POST /closed-requests"
        ]);

    public static MatrixTheoryData<Workbench, bool> LabsAndSwitch { get; } = new(Enum.GetValues<Workbench>(), [false, true]);

    public static TheoryData<Workbench, Workbench> TwoLabs { get; } =
    [
        .. from lab in Enum.GetValues<Workbench>()
           from other in Enum.GetValues<Workbench>()
           where lab != other
           select new TheoryDataRow<Workbench, Workbench>(lab, other)
    ];

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [MemberData(nameof(Labs))]
    public async Task HomeOffersTheLabToItsSpecialist(Workbench workbench)
    {
        var lab = TestedLab.Of(workbench);
        var data = new WorkbenchTestData(factory, lab);
        var kira = await data.SpecialistAsync();

        using var session = await data.Characters.SendAsync(kira, HttpMethod.Get, "/local/api/v1/device/character-session");

        Assert.Equal(lab.ScreenPath, (await ReadAsync(session)).LinkHref(lab.Relation));
    }

    [Theory]
    [MemberData(nameof(LabRequests))]
    public async Task CharacterWithoutAccessIsRefused(Workbench workbench, string request)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));

        using var response = await SendAsync(data, await data.Characters.SignedInAsync(), request);

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(LabRequests))]
    public async Task SpecialistOfAnotherLabIsRefused(Workbench workbench, string request)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var otherLab = TestedLab.All.First(lab => lab.Workbench != workbench);

        using var response = await SendAsync(data, await data.At(otherLab).SpecialistAsync(), request);

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(Labs))]
    public async Task ImprovementAloneGivesNoAccess(Workbench workbench)
    {
        var lab = TestedLab.Of(workbench);
        var data = new WorkbenchTestData(factory, lab);
        var kira = await data.Characters.SignedInAsync();
        await data.GameFlags.BuySkillAsync(kira.Summary.CharacterId, lab.ImprovementFlag);

        using var response = await data.Characters.SendAsync(kira, HttpMethod.Get, lab.ScreenPath);

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(Labs))]
    public async Task OpenToEveryoneOpensTheLab(Workbench workbench)
    {
        var lab = TestedLab.Of(workbench);
        var data = new WorkbenchTestData(factory, lab);
        var kira = await data.Characters.SignedInAsync();
        await data.GameFlags.SaveOpenToEveryoneAsync(0, lab.OpenedToEveryone);

        using var response = await data.Characters.SendAsync(kira, HttpMethod.Get, lab.ScreenPath);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(LabsAndSwitch))]
    public async Task FailureUsesUpTheCardsOnlyWithTheSwitchOn(Workbench workbench, bool usesUp)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var kira = await data.SpecialistAsync();
        await data.SaveFailureUsesUpAsync(usesUp);
        var cards = await data.UselessCardAsync();

        Assert.Equal(FailureOutcome(usesUp), await data.OutcomeOfAsync(kira, cards));
        Assert.Equal([!usesUp], await data.AreActiveAsync(cards));
    }

    [Theory]
    [MemberData(nameof(LabsAndSwitch))]
    public async Task ChangedFailureSwitchLeavesARunningAttemptAlone(Workbench workbench, bool wasOn)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var kira = await data.SpecialistAsync();
        await data.SaveFailureUsesUpAsync(wasOn);
        var attemptId = await data.StartedAsync(kira, await data.UselessCardAsync());
        await data.SaveFailureUsesUpAsync(!wasOn, version: 1);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal(FailureOutcome(wasOn), await data.OutcomeAsync(kira, attemptId));
    }

    [Theory]
    [MemberData(nameof(Labs))]
    public async Task ChangedWaitTimeLeavesARunningAttemptAlone(Workbench workbench)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var kira = await data.SpecialistAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForANewProductAsync());
        await data.SaveWaitAsync(600);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal("made", await data.OutcomeAsync(kira, attemptId));
    }

    [Theory]
    [MemberData(nameof(Labs))]
    public async Task WaitIsTheOneOfTheLab(Workbench workbench)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var kira = await data.SpecialistAsync();
        await data.SaveWaitAsync(90);

        using var response = await data.StartAsync(kira, await data.UselessCardAsync());

        Assert.Equal(90, (await ReadAsync(response)).Property("secondsLeft").GetInt32());
    }

    [Theory]
    [InlineData(Workbench.BiochemistryLab, 1, "beyondSkill")]
    [InlineData(Workbench.BiochemistryLab, 2, "made")]
    [InlineData(Workbench.MedicalChemistryLab, 1, "beyondSkill")]
    [InlineData(Workbench.MedicalChemistryLab, 2, "made")]
    [InlineData(Workbench.TechnicalWorkbench, 1, "beyondSkill")]
    [InlineData(Workbench.TechnicalWorkbench, 2, "made")]
    public async Task ImprovementOfTheLabDecidesWhatACharacterCanMake(Workbench workbench, int characterLevel, string outcome)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var kira = await data.SpecialistAsync(characterLevel);

        Assert.Equal(outcome, await data.OutcomeOfAsync(kira, await data.CardsForANewProductAsync(level: 2)));
    }

    [Theory]
    [MemberData(nameof(TwoLabs))]
    public async Task FailureSwitchOfAnotherLabUsesUpNothing(Workbench workbench, Workbench other)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var kira = await data.SpecialistAsync();
        await data.At(TestedLab.Of(other)).SaveFailureUsesUpAsync(true);

        Assert.Equal("nothingMade", await data.OutcomeOfAsync(kira, await data.UselessCardAsync()));
    }

    [Theory]
    [MemberData(nameof(TwoLabs))]
    public async Task NewAttemptStopsTheRunningOneAtAnotherLab(Workbench workbench, Workbench other)
    {
        var first = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var second = first.At(TestedLab.Of(other));
        var kira = await WithEveryLabAsync(first);
        var running = await first.StartedAsync(kira, await first.UselessCardAsync());
        await second.StartedAsync(kira, await second.UselessCardAsync());
        factory.Clock.Advance(DefaultWait);

        using var response = await first.AskAsync(kira, running);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(TwoLabs))]
    public async Task AttemptCannotBeFinishedAtAnotherLab(Workbench workbench, Workbench other)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var kira = await WithEveryLabAsync(data);
        var attemptId = await data.StartedAsync(kira, await data.CardsForANewProductAsync());
        factory.Clock.Advance(DefaultWait);

        using var response = await data.At(TestedLab.Of(other)).AskAsync(kira, attemptId);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(Labs))]
    public async Task StartsAtEveryLabCountTowardsOneLimit(Workbench workbench)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var kira = await WithEveryLabAsync(data);
        var benches = new List<(WorkbenchTestData Bench, Guid[] Cards)>();
        foreach (var bench in TestedLab.All.Select(data.At))
        {
            benches.Add((bench, await bench.UselessCardAsync()));
        }

        for (var start = 0; start < 10; start++)
        {
            var (bench, cards) = benches[start % benches.Count];
            await bench.StartedAsync(kira, cards);
        }

        using var response = await data.StartAsync(kira, benches.Single(bench => bench.Bench.ScreenPath == data.ScreenPath).Cards);

        Assert.Equal(TooMany, await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(Labs))]
    public async Task RepeatedMakeReturnsTheSameAttempt(Workbench workbench)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var kira = await data.SpecialistAsync();
        var cards = await data.CardsForANewProductAsync();
        var attemptId = await data.StartedAsync(kira, cards, RequestId);

        Assert.Equal(attemptId, await data.StartedAsync(kira, cards, RequestId));
    }

    [Theory]
    [InlineData(Workbench.BiochemistryLab, "biochemistryLab", "substance")]
    [InlineData(Workbench.MedicalChemistryLab, "medicalChemistryLab", "substance")]
    [InlineData(Workbench.TechnicalWorkbench, "technicalWorkbench", "item")]
    public async Task ProductWaitsAmongTheWorkbenchProducts(Workbench workbench, string name, string subjectKind)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var code = await data.MadeAsync(await data.SpecialistAsync(), await data.CardsForANewProductAsync());

        var product = Assert.Single((await data.ProductsAsync()).Entities()).GetProperty("properties");

        Assert.Equal((name, subjectKind, "Prototype", code, "waiting"),
            (product.GetProperty("workbench").GetString(), product.GetProperty("subjectKind").GetString(),
                product.GetProperty("productName").GetString(), product.GetProperty("pickupCode").GetString(),
                product.GetProperty("state").GetString()));
    }

    [Theory]
    [InlineData(Workbench.BiochemistryLab, "biochemistryLab")]
    [InlineData(Workbench.MedicalChemistryLab, "medicalChemistryLab")]
    [InlineData(Workbench.TechnicalWorkbench, "technicalWorkbench")]
    public async Task MyProductsNamesTheProductAndTheLab(Workbench workbench, string name)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var kira = await data.SpecialistAsync();
        await data.MadeAsync(kira, await data.CardsForANewProductAsync());

        using var response = await data.Characters.SendAsync(kira, HttpMethod.Get, MyProductsPath);

        var product = Assert.Single((await ReadAsync(response)).Entities()).GetProperty("properties");
        Assert.Equal((name, "Prototype"), (product.GetProperty("workbench").GetString(), product.GetProperty("name").GetString()));
    }

    private static async Task<SignedInCharacter> WithEveryLabAsync(WorkbenchTestData data)
    {
        var character = await data.Characters.SignedInAsync();
        await data.GameFlags.SaveOpenToEveryoneAsync(0,
            OpenToEveryone.Default with { MedicalChemistryLab = true, BiochemistryLab = true, TechnicalWorkbench = true });
        return character;
    }

    private static string FailureOutcome(bool usesUp) => usesUp ? "nothingMadeUsedUp" : "nothingMade";

    private static Task<HttpResponseMessage> SendAsync(WorkbenchTestData data, SignedInCharacter character, string request)
    {
        var parts = request.Split(' ');
        return data.Characters.SendAsync(character, new HttpMethod(parts[0]), $"{data.ScreenPath}{parts[1]}", parts[1] switch
        {
            "/cards" => new { code = "X" },
            "/attempts" => new { requestId = Guid.NewGuid(), cardIds = new[] { Guid.NewGuid() }, sawFailureWarning = false },
            "/closed-requests" => new { requestId = Guid.NewGuid() },
            _ => null
        });
    }
}
