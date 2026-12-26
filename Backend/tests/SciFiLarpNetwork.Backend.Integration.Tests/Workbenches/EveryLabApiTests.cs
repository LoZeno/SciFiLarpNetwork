using System.Net;
using SciFiLarpNetwork.Backend.Domain.Workbenches;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;
using static SciFiLarpNetwork.Backend.Tests.Integration.Workbenches.WorkbenchTestData;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Workbenches;

/// <summary>Who may use each lab, and that each lab follows its own settings (WEBFORM-23, WEBFORM-24).</summary>
[Collection("Workbenches database")]
public sealed class EveryLabApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string SomeAttempt = "attempts/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01";

    private static readonly ErrorSnapshot SkillRequired = new(HttpStatusCode.Forbidden, "errors.characterSkillRequired");

    public static TheoryData<Workbench> Labs { get; } = [Workbench.BiochemistryLab, Workbench.MedicalChemistryLab];

    public static MatrixTheoryData<Workbench, string> LabRequests { get; } = new(
        [Workbench.BiochemistryLab, Workbench.MedicalChemistryLab],
        [
            "GET ", "POST /cards", "POST /attempts", $"POST /{SomeAttempt}/result", $"DELETE /{SomeAttempt}",
            "POST /closed-requests"
        ]);

    public static MatrixTheoryData<Workbench, bool> LabsAndSwitch { get; } = new(
        [Workbench.BiochemistryLab, Workbench.MedicalChemistryLab], [false, true]);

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
    public async Task SpecialistOfTheOtherLabIsRefused(Workbench workbench, string request)
    {
        var data = new WorkbenchTestData(factory, TestedLab.Of(workbench));
        var otherLab = workbench == Workbench.BiochemistryLab ? TestedLab.MedicalChemistry : TestedLab.Biochemistry;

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
        var cards = await data.CardsAsync(await data.Substances.IngredientAsync("Salt"), 1);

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
        var attemptId = await data.StartedAsync(kira, await data.CardsAsync(await data.Substances.IngredientAsync("Salt"), 1));
        await data.SaveFailureUsesUpAsync(!wasOn, version: 1);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal(FailureOutcome(wasOn), await data.OutcomeAsync(kira, attemptId));
    }

    [Theory]
    [MemberData(nameof(Labs))]
    public async Task ChangedWaitTimeLeavesARunningAttemptAlone(Workbench workbench)
    {
        var lab = TestedLab.Of(workbench);
        var data = new WorkbenchTestData(factory, lab);
        var kira = await data.SpecialistAsync();
        var attemptId = await data.StartedAsync(kira, await data.CardsForAsync(await data.RecipeAsync(role: lab.Role)));
        await data.SaveWaitAsync(600);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal("made", await data.OutcomeAsync(kira, attemptId));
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
