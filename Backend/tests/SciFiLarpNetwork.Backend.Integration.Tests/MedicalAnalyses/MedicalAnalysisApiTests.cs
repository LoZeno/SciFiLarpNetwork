using System.Net;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Conditions;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Events.MedicalAnalysisEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.MedicalAnalyses;

/// <summary>Medical analyses of typed sample codes over HTTP (WEBFORM-06).</summary>
[Collection("MedicalAnalyses database")]
public sealed class MedicalAnalysisApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string ScreenPath = "/local/api/v1/device/medical-analysis";
    private const string AnalysesPath = $"{ScreenPath}/analyses";
    private const string Relation = "urn:scifilarnetwork:rels:medical-analysis";

    private static readonly Guid RequestId = new("5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01");
    private static readonly TimeSpan DefaultWait = TimeSpan.FromSeconds(30);
    private static readonly ErrorSnapshot Stopped = new(HttpStatusCode.Gone, "errors.analysisStopped");
    private static readonly ErrorSnapshot TooMany = new(HttpStatusCode.TooManyRequests, "errors.tooManyAnalysisAttempts");
    private static readonly ErrorSnapshot SkillRequired = new(HttpStatusCode.Forbidden, "errors.characterSkillRequired");

    private readonly ContactsTestData characters = new(factory);
    private readonly GameFlagTestData gameFlags = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private IConditionService Conditions => factory.Services.GetRequiredService<IConditionService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task HomeOffersTheAnalysisToACharacterWithTheSkill()
    {
        var medic = await MedicAsync();

        Assert.Equal(ScreenPath, (await SessionAsync(medic)).LinkHref(Relation));
    }

    [Fact]
    public async Task HomeDoesNotOfferTheAnalysisWithoutTheSkill()
    {
        var kira = await characters.SignedInAsync();

        Assert.Null((await SessionAsync(kira)).LinkHref(Relation));
    }

    [Theory]
    [InlineData("GET", ScreenPath)]
    [InlineData("POST", AnalysesPath)]
    [InlineData("GET", $"{AnalysesPath}/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01")]
    [InlineData("DELETE", $"{AnalysesPath}/5f0d7a11-93c4-4c6e-9b1e-0f2f6f2f7a01")]
    public async Task CharacterWithoutTheSkillIsRefused(string method, string path)
    {
        var kira = await characters.SignedInAsync();

        using var response = await characters.SendAsync(kira, new HttpMethod(method), path,
            method == "POST" ? new { requestId = RequestId, sampleCode = "XK42" } : null);

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Fact]
    public async Task OpenToEveryoneOpensTheAnalysisWithoutTheSkill()
    {
        var kira = await characters.SignedInAsync();
        await gameFlags.SaveOpenToEveryoneAsync(0, OpenToEveryone.Default with { MedicalAnalysis = true });

        using var response = await StartAsync(kira);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task ClosingTheFeatureHidesTheResultOfARunningAnalysis()
    {
        var kira = await characters.SignedInAsync();
        await gameFlags.SaveOpenToEveryoneAsync(0, OpenToEveryone.Default with { MedicalAnalysis = true });
        var analysisId = await StartedAsync(kira);
        await gameFlags.SaveOpenToEveryoneAsync(1, OpenToEveryone.Default);

        using var response = await AskAsync(kira, analysisId);

        Assert.Equal(SkillRequired, await ErrorAsync(response));
    }

    [Theory]
    [InlineData("XK42")]
    [InlineData(" xk42 ")]
    public async Task KnownCodeShowsItsConditionAfterTheWait(string typed)
    {
        var medic = await MedicAsync();
        await FeverAsync();
        var analysisId = await StartedAsync(medic, typed);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal(("conditions", "Fever: Feels weak"), await ResultAsync(medic, analysisId));
    }

    [Fact]
    public async Task ArchivedConditionStillAnswers()
    {
        var medic = await MedicAsync();
        var fever = await FeverAsync();
        await Conditions.ArchiveConditionAsync(fever.ConditionId, Token);
        var analysisId = await StartedAsync(medic);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal(("conditions", "Fever: Feels weak"), await ResultAsync(medic, analysisId));
    }

    [Fact]
    public async Task UnknownCodeIsANormalResultAfterTheWait()
    {
        var medic = await MedicAsync();
        var analysisId = await StartedAsync(medic, "NOTHERE");
        factory.Clock.Advance(DefaultWait);

        Assert.Equal(("notRecognized", ""), await ResultAsync(medic, analysisId));
    }

    [Theory]
    [InlineData("X")]
    [InlineData("XK-42")]
    [InlineData("")]
    [InlineData(null)]
    public async Task MalformedCodeIsRefusedAtOnce(string? typed)
    {
        var medic = await MedicAsync();

        using var response = await StartAsync(medic, typed);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidSampleCode"), await ErrorAsync(response));
    }

    [Fact]
    public async Task StartAnswersWithTheWholeWaitAndNothingOfTheResult()
    {
        var medic = await MedicAsync();
        await FeverAsync();

        using var response = await StartAsync(medic);

        var body = await ReadAsync(response);
        Assert.Equal((30, false),
            (body.Property("secondsLeft").GetInt32(), body.Root.GetRawText().Contains("Fever", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task AskingTooEarlyReturnsTheSecondsLeftAndNothingOfTheResult()
    {
        var medic = await MedicAsync();
        await FeverAsync();
        var analysisId = await StartedAsync(medic);
        factory.Clock.Advance(TimeSpan.FromSeconds(20));

        using var response = await AskAsync(medic, analysisId);

        var body = await ReadAsync(response);
        Assert.InRange(body.Property("secondsLeft").GetInt32(), 1, 10);
        Assert.DoesNotContain("Fever", body.Root.GetRawText(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task AskingTooEarlyDoesNotMakeTheWaitLonger()
    {
        var medic = await MedicAsync();
        await FeverAsync();
        var analysisId = await StartedAsync(medic);
        factory.Clock.Advance(TimeSpan.FromSeconds(20));
        using var early = await AskAsync(medic, analysisId);
        factory.Clock.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(("conditions", "Fever: Feels weak"), await ResultAsync(medic, analysisId));
    }

    [Fact]
    public async Task ChangedWaitTimeLeavesARunningAnalysisAlone()
    {
        var medic = await MedicAsync();
        await FeverAsync();
        var analysisId = await StartedAsync(medic);
        await SaveWaitAsync(600);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal(("conditions", "Fever: Feels weak"), await ResultAsync(medic, analysisId));
    }

    [Fact]
    public async Task WaitOfZeroAnswersAtOnce()
    {
        var medic = await MedicAsync();
        await FeverAsync();
        await SaveWaitAsync(0);

        using var response = await StartAsync(medic);

        Assert.Equal("conditions", (await ReadAsync(response)).Property("finding").GetString());
    }

    [Fact]
    public async Task RemovingTheCodeDuringTheWaitLeavesTheResultUnchanged()
    {
        var medic = await MedicAsync();
        var fever = await FeverAsync();
        var analysisId = await StartedAsync(medic);
        await ChangeAsync(fever, new ConditionDefinition("Fever", "Feels weak"));
        factory.Clock.Advance(DefaultWait);

        Assert.Equal(("conditions", "Fever: Feels weak"), await ResultAsync(medic, analysisId));
    }

    [Fact]
    public async Task EditingTheConditionDuringTheWaitLeavesTheResultUnchanged()
    {
        var medic = await MedicAsync();
        var fever = await FeverAsync();
        var analysisId = await StartedAsync(medic);
        await ChangeAsync(fever, new ConditionDefinition("Chill", "Feels cold") { SampleCodes = ["XK42"] });
        factory.Clock.Advance(DefaultWait);

        Assert.Equal(("conditions", "Fever: Feels weak"), await ResultAsync(medic, analysisId));
    }

    [Fact]
    public async Task CompletedAnalysisGivesTheSameAnswerAgain()
    {
        var medic = await MedicAsync();
        var fever = await FeverAsync();
        var analysisId = await StartedAsync(medic);
        factory.Clock.Advance(DefaultWait);
        var first = await ResultAsync(medic, analysisId);
        await ChangeAsync(fever, new ConditionDefinition("Chill", "Feels cold"));

        Assert.Equal(first, await ResultAsync(medic, analysisId));
    }

    [Fact]
    public async Task NewAnalysisStopsTheRunningOne()
    {
        var medic = await MedicAsync();
        var first = await StartedAsync(medic);
        await StartedAsync(medic, "OTHER1");
        factory.Clock.Advance(DefaultWait);

        using var response = await AskAsync(medic, first);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Fact]
    public async Task AnalysisOnASecondDeviceStopsTheFirst()
    {
        var medic = await MedicAsync();
        var first = await StartedAsync(medic);
        await StartedAsync(await characters.SignedInAgainAsync(medic));

        using var response = await AskAsync(medic, first);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Fact]
    public async Task AnotherSessionOfTheCharacterCannotReadTheAnalysis()
    {
        var medic = await MedicAsync();
        var analysisId = await StartedAsync(medic);

        using var response = await AskAsync(await characters.SignedInAgainAsync(medic), analysisId);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Fact]
    public async Task AnotherSessionOfTheCharacterCannotStopTheAnalysis()
    {
        var medic = await MedicAsync();
        await FeverAsync();
        var analysisId = await StartedAsync(medic);
        using var stop = await StopAsync(await characters.SignedInAgainAsync(medic), analysisId);
        factory.Clock.Advance(DefaultWait);

        Assert.Equal(("conditions", "Fever: Feels weak"), await ResultAsync(medic, analysisId));
    }

    [Fact]
    public async Task OfTwoOverlappingStartsTheSecondReplacesTheFirst()
    {
        var medic = await MedicAsync();
        Guid meanwhile = default;
        factory.NextCommit.ArmBeforeSaveOf<MedicalAnalysisStarted>(async () => meanwhile = await StartedAsync(medic, "OTHER1"));

        var last = await StartedAsync(medic);

        using var replaced = await AskAsync(medic, meanwhile);
        using var running = await AskAsync(medic, last);
        Assert.Equal((Stopped, HttpStatusCode.OK), (await ErrorAsync(replaced), running.StatusCode));
    }

    [Fact]
    public async Task LeavingTheScreenStopsTheAnalysis()
    {
        var medic = await MedicAsync();
        var analysisId = await StartedAsync(medic);
        using var stop = await StopAsync(medic, analysisId);
        factory.Clock.Advance(DefaultWait);

        using var response = await AskAsync(medic, analysisId);

        Assert.Equal((HttpStatusCode.NoContent, Stopped), (stop.StatusCode, await ErrorAsync(response)));
    }

    [Fact]
    public async Task StoppingACompletedAnalysisKeepsItsResult()
    {
        var medic = await MedicAsync();
        await FeverAsync();
        var analysisId = await StartedAsync(medic);
        factory.Clock.Advance(DefaultWait);
        using var stop = await StopAsync(medic, analysisId);

        Assert.Equal(("conditions", "Fever: Feels weak"), await ResultAsync(medic, analysisId));
    }

    [Fact]
    public async Task AnalysisOfAnotherCharacterCannotBeRead()
    {
        var analysisId = await StartedAsync(await MedicAsync());
        var zed = await characters.SignedInAsync("Zed", "zed");
        await gameFlags.SaveOpenToEveryoneAsync(0, OpenToEveryone.Default with { MedicalAnalysis = true });

        using var response = await AskAsync(zed, analysisId);

        Assert.Equal(Stopped, await ErrorAsync(response));
    }

    [Theory]
    [InlineData(30)]
    [InlineData(0)]
    public async Task EleventhStartWithinAMinuteIsRefused(int waitSeconds)
    {
        var medic = await MedicAsync();
        await SaveWaitAsync(waitSeconds);
        await StartManyAsync(medic, 10);

        using var response = await StartAsync(medic);

        Assert.Equal((TooMany, true), (await ErrorAsync(response), response.Headers.RetryAfter?.Delta > TimeSpan.Zero));
    }

    [Fact]
    public async Task RefusedStartLeavesTheRunningAnalysisAlone()
    {
        var medic = await MedicAsync();
        await StartManyAsync(medic, 9);
        var running = await StartedAsync(medic);
        using var refused = await StartAsync(medic);

        using var response = await AskAsync(medic, running);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task StartWorksAgainOnceTheMinuteHasPassed()
    {
        var medic = await MedicAsync();
        await StartManyAsync(medic, 10);
        factory.Clock.Advance(TimeSpan.FromMinutes(1));

        using var response = await StartAsync(medic);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task RepeatedStartReturnsTheSameAnalysisAndStartTime()
    {
        var medic = await MedicAsync();
        using var first = await StartAsync(medic, requestId: RequestId);
        factory.Clock.Advance(TimeSpan.FromSeconds(5));

        using var repeated = await StartAsync(medic, requestId: RequestId);

        Assert.Equal(await IdentityAsync(first), await IdentityAsync(repeated));
    }

    [Fact]
    public async Task RepeatedStartIsAnsweredPastTheLimit()
    {
        var medic = await MedicAsync();
        await StartManyAsync(medic, 9);
        using var first = await StartAsync(medic, requestId: RequestId);

        using var repeated = await StartAsync(medic, requestId: RequestId);

        Assert.Equal(await IdentityAsync(first), await IdentityAsync(repeated));
    }

    [Fact]
    public async Task RepeatedStartUsesUpNoStart()
    {
        var medic = await MedicAsync();
        for (var copy = 0; copy < 5; copy++)
        {
            using var repeated = await StartAsync(medic, requestId: RequestId);
        }

        await StartManyAsync(medic, 8);

        using var tenth = await StartAsync(medic);

        Assert.Equal(HttpStatusCode.Created, tenth.StatusCode);
    }

    [Fact]
    public async Task TwoOverlappingCopiesOfOneStartReturnTheSameAnalysis()
    {
        var medic = await MedicAsync();
        Guid copy = default;
        factory.NextCommit.ArmBeforeSaveOf<MedicalAnalysisStarted>(
            async () => copy = await StartedAsync(medic, requestId: RequestId));

        Assert.Equal(await StartedAsync(medic, requestId: RequestId), copy);
    }

    [Fact]
    public async Task RepeatedStartOfAReplacedAnalysisSaysItWasStopped()
    {
        var medic = await MedicAsync();
        await StartedAsync(medic, requestId: RequestId);
        await StartedAsync(medic, "OTHER1");

        using var repeated = await StartAsync(medic, requestId: RequestId);

        Assert.Equal(Stopped, await ErrorAsync(repeated));
    }

    [Fact]
    public async Task SameRequestIdWithAnotherCodeIsRefused()
    {
        var medic = await MedicAsync();
        await StartedAsync(medic, requestId: RequestId);

        using var response = await StartAsync(medic, "OTHER1", RequestId);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.requestIdInUse"), await ErrorAsync(response));
    }

    [Fact]
    public async Task EmptyRequestIdIsRefused()
    {
        var medic = await MedicAsync();

        using var response = await StartAsync(medic, requestId: Guid.Empty);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    /// <summary>A signed-in character that owns a skill with Gives Medical Analysis.</summary>
    private async Task<SignedInCharacter> MedicAsync()
    {
        var character = await characters.SignedInAsync();
        await gameFlags.BuySkillAsync(character.Summary.CharacterId, GameFlag.GivesMedicalAnalysis);
        return character;
    }

    private async Task<ConditionSummary> FeverAsync() =>
        (await Conditions.CreateConditionAsync(
            new ConditionDefinition("Fever", "Feels weak") { SampleCodes = ["XK42"] }, Token)).Value!;

    private async Task ChangeAsync(ConditionSummary condition, ConditionDefinition definition) =>
        Assert.Equal(ConditionOutcome.Succeeded,
            (await Conditions.UpdateConditionAsync(condition.ConditionId, condition.Version, definition, Token)).Outcome);

    private async Task SaveWaitAsync(int seconds) =>
        Assert.Equal(GameSettingsOutcome.Succeeded,
            (await factory.Services.GetRequiredService<IGameSettingsService<WaitTimes>>()
                .SaveAsync(0, WaitTimes.Default with { MedicalAnalysisSeconds = seconds }, Token)).Outcome);

    private Task<HttpResponseMessage> StartAsync(SignedInCharacter character, string? sampleCode = "XK42",
        Guid? requestId = null) =>
        characters.SendAsync(character, HttpMethod.Post, AnalysesPath,
            new { requestId = requestId ?? Guid.NewGuid(), sampleCode });

    private async Task<Guid> StartedAsync(SignedInCharacter character, string? sampleCode = "XK42", Guid? requestId = null)
    {
        using var response = await StartAsync(character, sampleCode, requestId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await ReadAsync(response)).Property("analysisId").GetGuid();
    }

    private async Task StartManyAsync(SignedInCharacter character, int count)
    {
        for (var index = 0; index < count; index++)
        {
            await StartedAsync(character, $"GUESS{index}");
        }
    }

    private Task<HttpResponseMessage> AskAsync(SignedInCharacter character, Guid analysisId) =>
        characters.SendAsync(character, HttpMethod.Get, $"{AnalysesPath}/{analysisId:D}");

    private Task<HttpResponseMessage> StopAsync(SignedInCharacter character, Guid analysisId) =>
        characters.SendAsync(character, HttpMethod.Delete, $"{AnalysesPath}/{analysisId:D}");

    private async Task<(string? Finding, string Conditions)> ResultAsync(SignedInCharacter character, Guid analysisId)
    {
        using var response = await AskAsync(character, analysisId);
        var body = await ReadAsync(response);
        return (body.Property("finding").GetString(),
            string.Join("; ", body.Property("conditions").EnumerateArray().Select(condition =>
                $"{condition.GetProperty("name").GetString()}: {condition.GetProperty("description").GetString()}")));
    }

    private static async Task<(Guid AnalysisId, DateTimeOffset StartedAtUtc)> IdentityAsync(HttpResponseMessage response)
    {
        var body = await ReadAsync(response);
        return (body.Property("analysisId").GetGuid(), body.Property("startedAtUtc").GetDateTimeOffset());
    }

    private async Task<SirenDocument> SessionAsync(SignedInCharacter character) =>
        await ReadAsync(await characters.SendAsync(character, HttpMethod.Get, "/local/api/v1/device/character-session"));
}
