using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using SciFiLarpNetwork.Backend.Infrastructure.GameSettings.GameSettingsDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.GameSettings;

/// <summary>What the Hacking section adds to the rules every section follows (<see cref="GameSettingsApiTests"/>).</summary>
[Collection("GameSettings database")]
public sealed class HackingSettingsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string HackingPath = "/local/api/v1/game-settings/hacking";
    private const string PreviewPath = $"{HackingPath}/preview";
    private const string OutsideLimits = "errors.invalidHackingSetting";
    private const string NoHits = "errors.noRequiredHits";
    private const string TooShort = "errors.hackingTimeTooShort";

    public static TheoryData<string, string> RefusedSettings => new()
    {
        { """{"penaltyCharacterCount":32}""", OutsideLimits },
        { """{"maxKeystrokesPerSecond":0}""", OutsideLimits },
        { """{"cooldownSecondsPerDifficulty":901}""", OutsideLimits },
        { """{"alertIntervalMinutes":0}""", OutsideLimits },
        { """{"alertChancePerLevel":101}""", OutsideLimits },
        { """{"minimumPlantingLevel":0}""", OutsideLimits },
        { """{"plantingBonus":11}""", OutsideLimits },
        { """{"plantedStoryHours":73}""", OutsideLimits },
        { """{"remoteDifficultyBonus":11}""", OutsideLimits },
        { """{"requiredHitsBase":0,"requiredHitsPerDifficulty":0}""", NoHits },
        { """{"durationBaseSeconds":9,"durationSecondsPerLevel":0}""", TooShort }
    };

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SectionShowsTheLimitsOfItsNumbers()
    {
        using var client = CreateClient(factory);

        using var response = await SendAsync(client, HttpMethod.Get, HackingPath, await ReaderTokenAsync(factory, client));

        AssertJson(
            """
            {"penaltyCharacterCount":{"minimum":0,"maximum":31},"maxKeystrokesPerSecond":{"minimum":1,"maximum":20},
            "requiredHitsBase":{"minimum":0,"maximum":50},"requiredHitsPerDifficulty":{"minimum":0,"maximum":20},
            "durationBaseSeconds":{"minimum":0,"maximum":600},"durationSecondsPerLevel":{"minimum":0,"maximum":120},
            "cooldownSecondsPerDifficulty":{"minimum":0,"maximum":900},"encryptionSecondsPerLevel":{"minimum":0,"maximum":300},
            "encryptionGroupPercent":{"minimum":1,"maximum":99},"longestEncryptionMinutes":{"minimum":1,"maximum":240},
            "encryptionMinimumItems":{"minimum":1,"maximum":200},"alertIntervalMinutes":{"minimum":1,"maximum":60},
            "alertChancePerLevel":{"minimum":0,"maximum":100},"minimumPlantingLevel":{"minimum":1,"maximum":20},
            "plantingBonus":{"minimum":0,"maximum":10},"plantedStoryHours":{"minimum":1,"maximum":72},
            "remoteDifficultyBonus":{"minimum":0,"maximum":10}}
            """,
            (await ReadAsync(response)).Property("limits"));
    }

    /// <summary>The Management app shows the settings in the order of the answer.</summary>
    [Fact]
    public async Task SectionKeepsTheSettingsOfEncryptionsTogether()
    {
        using var client = CreateClient(factory);

        using var response = await SendAsync(client, HttpMethod.Get, HackingPath, await ReaderTokenAsync(factory, client));

        Assert.Equal(
            Settings("{}").Select(setting => setting.Key),
            (await ReadAsync(response)).Property("values").EnumerateObject().Select(setting => setting.Name));
    }

    [Theory]
    [MemberData(nameof(RefusedSettings))]
    public async Task RefusedSaveHasItsStableCode(string change, string code)
    {
        using var client = CreateClient(factory);
        var body = Settings(change);
        body["version"] = 0;

        using var response = await SendAsync(client, HttpMethod.Put, HackingPath,
            await AdministratorTokenAsync(factory, client), payload: body);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, code), await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(RefusedSettings))]
    public async Task PreviewOfRefusedSettingsHasTheSameCode(string change, string code)
    {
        using var client = CreateClient(factory);

        using var response = await PreviewAsync(client, await AdministratorTokenAsync(factory, client), Settings(change));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, code), await ErrorAsync(response));
    }

    [Fact]
    public async Task PreviewShowsWhatUnsavedSettingsGive()
    {
        using var client = CreateClient(factory);

        using var response = await PreviewAsync(client, await AdministratorTokenAsync(factory, client),
            Settings("""{"requiredHitsBase":10,"cooldownSecondsPerDifficulty":60,"maxKeystrokesPerSecond":2}"""));

        AssertJson(
            """
            {"level":8,"requiredHits":18,"cooldownSeconds":480,"durationSeconds":140,"encryptionKeys":480,
            "shortestEncryptionSeconds":240,"smallFolderSeconds":900,"largeFolderSeconds":900}
            """,
            (await ReadAsync(response)).Property("rows")[7]);
    }

    [Fact]
    public async Task PreviewSavesNothing()
    {
        using var client = CreateClient(factory);

        using var response = await PreviewAsync(client, await AdministratorTokenAsync(factory, client),
            Settings("""{"requiredHitsBase":10}"""));

        Assert.Empty(await factory.LoadStreamEventsAsync(HackingSettingsDocument.StreamId));
    }

    [Fact]
    public async Task ReaderCanPreview()
    {
        using var client = CreateClient(factory);

        using var response = await PreviewAsync(client, await ReaderTokenAsync(factory, client), Settings("{}"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task PreviewNeedsAManagementSession()
    {
        using var client = CreateClient(factory);

        using var response = await PreviewAsync(client, null, Settings("{}"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task PlayersDeviceCannotPreview()
    {
        using var client = CreateClient(factory);
        var network = await new NetworkSignIn.NetworkSignInTestData(factory).DefaultNetworkAsync();
        var secret = await RegisterAsync(client, await AdministratorTokenAsync(factory, client), "Lab terminal", network);

        using var response = await SendAsync(client, HttpMethod.Post, PreviewPath, null, secret, Settings("{}"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    private static Task<HttpResponseMessage> PreviewAsync(HttpClient client, string? token, JsonObject settings) =>
        SendAsync(client, HttpMethod.Post, PreviewPath, token, payload: settings);

    /// <summary>The default settings with some changed.</summary>
    private static JsonObject Settings(string changes)
    {
        var settings = JsonNode.Parse(
            """
            {"penaltyCharacterCount":0,"maxKeystrokesPerSecond":3,"requiredHitsBase":4,"requiredHitsPerDifficulty":1,
            "durationBaseSeconds":44,"durationSecondsPerLevel":12,"cooldownSecondsPerDifficulty":120,
            "encryptionSecondsPerLevel":30,"encryptionGroupPercent":50,"limitsEncryptionTime":true,
            "longestEncryptionMinutes":15,"encryptionMinimumItems":10,"alertIntervalMinutes":3,"alertChancePerLevel":10,
            "minimumPlantingLevel":3,"plantingBonus":2,"plantedStoryHours":4,
            "remoteDifficultyBonus":2,"showLevelsToHackers":false}
            """)!.AsObject();
        foreach (var change in JsonNode.Parse(changes)!.AsObject())
        {
            settings[change.Key] = change.Value!.DeepClone();
        }

        return settings;
    }

    private static void AssertJson(string expected, JsonElement actual) =>
        Assert.True(JsonNode.DeepEquals(JsonNode.Parse(expected), JsonNode.Parse(actual.GetRawText())), actual.GetRawText());
}
