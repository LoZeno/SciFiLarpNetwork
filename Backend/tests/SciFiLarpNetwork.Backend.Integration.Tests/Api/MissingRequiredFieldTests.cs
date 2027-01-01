using System.Net;
using System.Text.Json;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api;

[Collection("Api database")]
public sealed class MissingRequiredFieldTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string ApiPath = "/local/api/v1";
    private static readonly string[] CardTemplateKinds = ["character", "item", "ingredient", "substance", "datapad"];

    private static readonly string[] HackingSettings =
    [
        "\"penaltyCharacterCount\":0",
        "\"maxKeystrokesPerSecond\":3",
        "\"requiredHitsBase\":4",
        "\"requiredHitsPerDifficulty\":1",
        "\"durationBaseSeconds\":44",
        "\"durationSecondsPerLevel\":12",
        "\"cooldownSecondsPerDifficulty\":120",
        "\"encryptionSecondsPerLevel\":30",
        "\"encryptionGroupPercent\":50",
        "\"limitsEncryptionTime\":true",
        "\"longestEncryptionMinutes\":15",
        "\"encryptionMinimumItems\":10",
        "\"alertIntervalMinutes\":3",
        "\"alertChancePerLevel\":10",
        "\"minimumPlantingLevel\":3",
        "\"plantingBonus\":2",
        "\"plantedStoryHours\":4",
        "\"remoteDifficultyBonus\":2",
        "\"showLevelsToHackers\":false"
    ];

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [MemberData(nameof(RequestsWithAMissingField))]
    public async Task RequestWithAMissingFieldIsAValidationError(string method, string path, string body)
    {
        using var client = factory.CreateClient();
        await factory.BootstrapAdministratorAsync();
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");

        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(
            client, new HttpMethod(method), path, token, JsonDocument.Parse(body).RootElement);

        Assert.Equal((HttpStatusCode.BadRequest, "errors.validation"), (response.StatusCode, await ErrorCodeAsync(response)));
    }

    public static TheoryData<string, string, string> RequestsWithAMissingField()
    {
        var data = new TheoryData<string, string, string>
        {
            { "POST", $"{ApiPath}/networks", """{"code":"rim","name":"Outer Rim"}""" },
            { "PUT", $"{ApiPath}/networks/{Guid.NewGuid():D}", """{"version":1,"name":"Outer Rim"}""" },
            { "POST", $"{ApiPath}/networks", """{"code":"rim","name":"Outer Rim","theme":"red"}""" },
            { "PUT", $"{ApiPath}/networks/{Guid.NewGuid():D}", """{"version":1,"name":"Outer Rim","theme":"red"}""" },
            { "POST", $"{ApiPath}/players", """{"displayName":"Ann"}""" },
            { "POST", $"{ApiPath}/players/{Guid.NewGuid():D}/characters", """{"name":"Kira"}""" },
            {
                "POST", $"{ApiPath}/players/{Guid.NewGuid():D}/characters",
                """{"name":"Kira","experiencePoints":0,"newStats":[{"name":"Strength","number":3}]}"""
            },
            {
                "POST", $"{ApiPath}/players/{Guid.NewGuid():D}/characters",
                """{"name":"Kira","experiencePoints":0,"statValues":[{"number":3}]}"""
            },
            { "POST", $"{ApiPath}/skills", """{"name":"Hacking I"}""" },
            { "PUT", $"{ApiPath}/skills/{Guid.NewGuid():D}", """{"version":1,"name":"Hacking I"}""" },
            {
                "POST", $"{ApiPath}/events/{Guid.NewGuid():D}/close",
                $$"""{"version":1,"awards":[{"characterId":"{{Guid.NewGuid():D}}","dayIds":[]}]}"""
            },
            {
                "PUT", $"{ApiPath}/items/{Guid.NewGuid():D}",
                $$"""{"version":1,"name":"X","itemTypeId":"{{Guid.NewGuid():D}}","rarityId":"{{Guid.NewGuid():D}}","cost":0}"""
            },
            {
                "PUT", $"{ApiPath}/substances/{Guid.NewGuid():D}",
                $$"""{"version":1,"name":"X","substanceTypeId":"{{Guid.NewGuid():D}}","rarityId":"{{Guid.NewGuid():D}}","cost":0,"useMode":"contact","efficacy":0}"""
            },
            {
                "PUT", $"{ApiPath}/game-settings/wait-times",
                """
                {"version":0,"medicalAnalysisSeconds":30,"medicalChemistryLabSeconds":45,"biochemistryLabSeconds":45,
                "itemIdentificationSeconds":5,"substanceIdentificationSeconds":5}
                """
            },
            {
                "PUT", $"{ApiPath}/game-settings/wait-times",
                """
                {"version":0,"medicalAnalysisSeconds":30,"medicalChemistryLabSeconds":45,"biochemistryLabSeconds":45,
                "technicalWorkbenchSeconds":45,"substanceIdentificationSeconds":5}
                """
            },
            {
                "PUT", $"{ApiPath}/game-settings/wait-times",
                """
                {"version":0,"medicalAnalysisSeconds":30,"medicalChemistryLabSeconds":45,"biochemistryLabSeconds":45,
                "technicalWorkbenchSeconds":45,"itemIdentificationSeconds":5}
                """
            },
            {
                "PUT", $"{ApiPath}/game-settings/failure-uses-up-inputs",
                """{"version":0,"medicalChemistryLab":true,"biochemistryLab":true}"""
            },
            {
                "PUT", $"{ApiPath}/game-settings/open-to-everyone",
                """
                {"version":0,"substanceIdentification":true,"toxinIdentification":true,"medicalAnalysis":true,
                "medicalChemistryLab":true,"biochemistryLab":true}
                """
            },
            { "POST", $"{ApiPath}/hacking-plugs", """{"name":"X","kind":"guarantee","level":1,"usageMode":"permanent"}""" },
            { "POST", $"{ApiPath}/hacking-plugs", $$"""{"plugId":"{{Guid.NewGuid():D}}","name":"X","level":1,"usageMode":"permanent"}""" },
            { "POST", $"{ApiPath}/hacking-plugs", $$"""{"plugId":"{{Guid.NewGuid():D}}","name":"X","kind":"guarantee","level":1}""" },
            { "PUT", $"{ApiPath}/hacking-plugs/{Guid.NewGuid():D}", """{"name":"X","kind":"guarantee","level":1,"usageMode":"permanent"}""" },
            { "PUT", $"{ApiPath}/hacking-plugs/{Guid.NewGuid():D}", """{"version":1,"name":"X","level":1,"usageMode":"permanent"}""" },
            { "PUT", $"{ApiPath}/hacking-plugs/{Guid.NewGuid():D}", """{"version":1,"name":"X","kind":"guarantee","level":1}""" },
            { "POST", $"{ApiPath}/hacking-plugs/cards", "{}" },
            { "POST", $"{ApiPath}/hacking-plugs/cards/preview", "{}" },
            { "POST", $"{ApiPath}/workbench-products/print",$$"""{"printId":"{{Guid.NewGuid():D}}"}""" },
            { "POST", $"{ApiPath}/workbench-products/{Guid.NewGuid():D}/hand-over", """{"pickupCode":"ABC234"}""" },
            {
                "POST", $"{ApiPath}/workbench-products/{Guid.NewGuid():D}/cancel",
                $$"""{"requestId":"{{Guid.NewGuid():D}}"}"""
            },
            {
                "POST", $"{ApiPath}/workbench-products/closed-requests",
                $$"""{"requestId":"{{Guid.NewGuid():D}}"}"""
            }
        };
        foreach (var missing in HackingSettings)
        {
            var settings = string.Join(',', HackingSettings.Where(setting => setting != missing));
            data.Add("PUT", $"{ApiPath}/game-settings/hacking", $$"""{"version":0,{{settings}}}""");
            data.Add("POST", $"{ApiPath}/game-settings/hacking/preview", $$"""{{{settings}}}""");
        }

        foreach (var kind in CardTemplateKinds)
        {
            data.Add("PUT", $"{ApiPath}/card-templates/{kind}", """{"content":"I2xldCB4ID0gMQ=="}""");
            data.Add("POST", $"{ApiPath}/card-templates/{kind}/reset", "{}");
        }

        return data;
    }

    private static async Task<string?> ErrorCodeAsync(HttpResponseMessage response)
    {
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return body.RootElement.GetProperty("properties").GetProperty("code").GetString();
    }
}
