using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.GameSettings;

[Collection("GameSettings database")]
public sealed class GameSettingsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string RootPath = "/local/api/v1";
    private const string SettingsPath = $"{RootPath}/game-settings";
    private const string WaitTimesPath = $"{SettingsPath}/wait-times";
    private const string FailurePath = $"{SettingsPath}/failure-uses-up-inputs";
    private const string OpenPath = $"{SettingsPath}/open-to-everyone";
    private const string HackingPath = $"{SettingsPath}/hacking";

    public static TheoryData<string, string> SavesOfEachSection => new()
    {
        { WaitTimesPath, WaitTimesBody(0, 10) },
        { FailurePath, """{"version":0,"medicalChemistryLab":true,"biochemistryLab":false,"technicalWorkbench":true}""" },
        {
            OpenPath,
            """
            {"version":0,"substanceIdentification":true,"toxinIdentification":false,"medicalAnalysis":true,
            "medicalChemistryLab":false,"biochemistryLab":true,"technicalWorkbench":false}
            """
        },
        {
            HackingPath,
            """
            {"version":0,"penaltyCharacterCount":1,"maxKeystrokesPerSecond":2,"requiredHitsBase":3,
            "requiredHitsPerDifficulty":4,"durationBaseSeconds":50,"durationSecondsPerLevel":6,
            "cooldownSecondsPerDifficulty":7,"encryptionSecondsPerLevel":8,"encryptionGroupPercent":9,
            "limitsEncryptionTime":false,"longestEncryptionMinutes":10,"encryptionMinimumItems":11,
            "alertIntervalMinutes":12,"alertChancePerLevel":13,"minimumPlantingLevel":14,"plantingBonus":10,
            "plantedStoryHours":15,"remoteDifficultyBonus":5,"showLevelsToHackers":true}
            """
        }
    };

    public static TheoryData<string> Sections => [WaitTimesPath, FailurePath, OpenPath, HackingPath];

    public static TheoryData<string> EveryPath => [SettingsPath, WaitTimesPath, FailurePath, OpenPath, HackingPath];

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ReaderFindsTheSettingsInTheNavigation()
    {
        using var client = CreateClient(factory);

        var root = await GetAsync(client, await ReaderTokenAsync(factory, client), RootPath);

        Assert.Equal(SettingsPath, root.LinkHref(SirenRelations.GameSettings));
    }

    [Fact]
    public async Task VisitorDoesNotFindTheSettingsInTheNavigation()
    {
        using var client = CreateClient(factory);

        Assert.Null((await GetAsync(client, null, RootPath)).LinkHref(SirenRelations.GameSettings));
    }

    [Fact]
    public async Task SettingsListTheirSections()
    {
        using var client = CreateClient(factory);

        var settings = await GetAsync(client, await ReaderTokenAsync(factory, client), SettingsPath);

        Assert.Equal([WaitTimesPath, FailurePath, OpenPath, HackingPath], settings.EntityHrefs());
    }

    [Fact]
    public async Task SectionShowsTheValuesInForceAndTheDefaults()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        using var saved = await PutAsync(client, token, WaitTimesPath, WaitTimesBody(0, 10));

        var section = await GetAsync(client, token, WaitTimesPath);

        Assert.Equal(
            (1, 10, 30),
            (section.Property("version").GetInt32(),
                section.Property("values").GetProperty("medicalAnalysisSeconds").GetInt32(),
                section.Property("defaults").GetProperty("medicalAnalysisSeconds").GetInt32()));
    }

    [Theory]
    [MemberData(nameof(Sections))]
    public async Task ReaderIsNotOfferedToSave(string path)
    {
        using var client = CreateClient(factory);

        Assert.DoesNotContain("save-game-settings",
            (await GetAsync(client, await ReaderTokenAsync(factory, client), path)).ActionNames());
    }

    [Theory]
    [MemberData(nameof(Sections))]
    public async Task AdministratorIsOfferedToSave(string path)
    {
        using var client = CreateClient(factory);

        Assert.Contains("save-game-settings",
            (await GetAsync(client, await AdministratorTokenAsync(factory, client), path)).ActionNames());
    }

    [Theory]
    [InlineData("en", "Medical analysis (seconds)")]
    [InlineData("it", "Analisi medica (secondi)")]
    public async Task SaveFieldsAreNamedInTheRequestLanguage(string language, string title)
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        client.DefaultRequestHeaders.AcceptLanguage.ParseAdd(language);

        var fields = (await GetAsync(client, token, WaitTimesPath)).Root.GetProperty("actions")[0].GetProperty("fields");

        Assert.Equal(title, fields[1].GetProperty("title").GetString());
    }

    [Theory]
    [MemberData(nameof(SavesOfEachSection))]
    public async Task SavedValuesAreTheOnesSent(string path, string body)
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        using var response = await PutAsync(client, token, path, body);

        var values = (await GetAsync(client, token, path)).Property("values");

        Assert.Equal(
            Parse(body).EnumerateObject().Where(field => field.Name != "version").ToDictionary(field => field.Name, field => field.Value.ToString()),
            values.EnumerateObject().ToDictionary(field => field.Name, field => field.Value.ToString()));
    }

    [Theory]
    [MemberData(nameof(SavesOfEachSection))]
    public async Task ReaderCannotSave(string path, string body)
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(factory, client);

        using var response = await PutAsync(client, token, path, body);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(EveryPath))]
    public async Task SettingsNeedAManagementSession(string path)
    {
        using var client = CreateClient(factory);

        using var response = await SendAsync(client, HttpMethod.Get, path, null);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(EveryPath))]
    public async Task PlayersDeviceCannotReadTheSettings(string path)
    {
        using var client = CreateClient(factory);
        var network = await new NetworkSignIn.NetworkSignInTestData(factory).DefaultNetworkAsync();
        var secret = await RegisterAsync(client, await AdministratorTokenAsync(factory, client), "Lab terminal", network);

        using var response = await SendAsync(client, HttpMethod.Get, path, null, secret);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(601)]
    public async Task WaitOutsideTheLimitsHasItsStableCode(int seconds)
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);

        using var response = await PutAsync(client, token, WaitTimesPath, WaitTimesBody(0, seconds));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidWaitTime"), await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(SavesOfEachSection))]
    public async Task SecondSaveOnTheSameVersionIsAConflict(string path, string body)
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        using var first = await PutAsync(client, token, path, body);

        using var second = await PutAsync(client, token, path, body);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.staleVersion"), await ErrorAsync(second));
    }

    [Fact]
    public async Task SaveIsRecordedWithTheAdministrator()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        using var response = await PutAsync(client, token, WaitTimesPath, WaitTimesBody(0, 10));

        var stored = (await factory.LoadStreamEventsAsync(WaitTimesDocument.StreamId)).Single();

        Assert.Equal((await factory.LoadAccountDocumentsAsync()).Single().Id.ToString("D"), stored.UserName);
    }

    private static string WaitTimesBody(long version, int medicalAnalysisSeconds) =>
        $$"""
        {"version":{{version}},"medicalAnalysisSeconds":{{medicalAnalysisSeconds}},"medicalChemistryLabSeconds":20,
        "biochemistryLabSeconds":0,"technicalWorkbenchSeconds":600,"itemIdentificationSeconds":7,
        "substanceIdentificationSeconds":8}
        """;

    private static JsonElement Parse(string json) => JsonDocument.Parse(json).RootElement;

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, string token, string path, string body) =>
        SendAsync(client, HttpMethod.Put, path, token, payload: Parse(body));

    private static async Task<SirenDocument> GetAsync(HttpClient client, string? token, string path)
    {
        using var response = await SendAsync(client, HttpMethod.Get, path, token);
        return await ReadAsync(response);
    }
}
