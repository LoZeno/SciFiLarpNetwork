using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Conditions;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Conditions;

[Collection("Conditions database")]
public sealed class ConditionsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string PlayersPath = "/local/api/v1/players";
    private const string CharactersPath = "/local/api/v1/characters";
    private const string ConditionsPath = "/local/api/v1/conditions";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task DiscoveryLinksToTheConditions()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await GetAsync(client, token, "/local/api/v1");

        Assert.Equal(ConditionsPath, (await ReadAsync(response)).LinkHref(SirenRelations.Conditions));
    }

    [Fact]
    public async Task AdministratorSeesTheCreateActionAndTheCharactersLink()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await GetAsync(client, token, ConditionsPath);

        var document = await ReadAsync(response);
        Assert.Equal(("create-condition", CharactersPath),
            (string.Join(",", document.ActionNames()), document.LinkHref(SirenRelations.Characters)));
    }

    [Fact]
    public async Task ReaderSeesConditionsWithoutActions()
    {
        using var client = factory.CreateClient();
        await factory.CreateReaderAccountAsync(client);
        var conditionId = await CreateConditionAsync("Fever");
        var token = await AdministratorAuthenticationFactory.SignInReaderAsync(client);

        using var collection = await GetAsync(client, token, ConditionsPath);
        using var entity = await GetAsync(client, token, $"{ConditionsPath}/{conditionId:D}");

        Assert.Equal((0, 0), ((await ReadAsync(collection)).ActionNames().Length, (await ReadAsync(entity)).ActionNames().Length));
    }

    [Fact]
    public async Task ReaderSeesTheSampleCodes()
    {
        using var client = factory.CreateClient();
        await factory.CreateReaderAccountAsync(client);
        await factory.Services.GetRequiredService<IConditionService>().CreateConditionAsync(
            new ConditionDefinition("Fever", "Feels weak") { SampleCodes = ["XK42"] }, Token);
        var token = await AdministratorAuthenticationFactory.SignInReaderAsync(client);

        using var response = await GetAsync(client, token, ConditionsPath);

        var fever = (await ReadAsync(response)).Root.GetProperty("entities")[0].GetProperty("properties");
        Assert.Equal("XK42", fever.GetProperty("sampleCodes")[0].GetString());
    }

    [Fact]
    public async Task ReaderCannotCreateAConditionOrAssignOne()
    {
        using var client = factory.CreateClient();
        await factory.CreateReaderAccountAsync(client);
        var characterId = await CreateCharacterAsync(client, await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1"));
        var conditionId = await CreateConditionAsync("Fever");
        var token = await AdministratorAuthenticationFactory.SignInReaderAsync(client);

        using var create = await PostAsync(client, token, ConditionsPath, new { name = "Rash", description = "Itches", sampleCodes = Array.Empty<string>() });
        using var assign = await PostAsync(client, token, AssignPath(characterId), new { version = 1, conditionId });
        using var conditions = await GetAsync(client, token, AssignPath(characterId));

        Assert.Equal((HttpStatusCode.Forbidden, HttpStatusCode.Forbidden, 0),
            (create.StatusCode, assign.StatusCode, (await ReadAsync(conditions)).ActionNames().Length));
    }

    [Fact]
    public async Task AdministratorCreatesAConditionWithItsChangeActions()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await PostAsync(client, token, ConditionsPath, new { name = " Fever ", description = "Feels weak", sampleCodes = Array.Empty<string>() });

        var document = await ReadAsync(response);
        Assert.Equal((HttpStatusCode.Created, "Fever", "update-condition,archive-condition"),
            (response.StatusCode, document.Property("name").GetString(), string.Join(",", document.ActionNames())));
    }

    [Fact]
    public async Task MissingDescriptionIsAValidationError()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await PostAsync(client, token, ConditionsPath, new { name = "Fever" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task TooLongDescriptionReturnsItsStableCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await PostAsync(client, token, ConditionsPath, new { name = "Fever", description = new string('d', 2001), sampleCodes = Array.Empty<string>() });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidConditionDescription"), await ErrorAsync(response));
    }

    [Fact]
    public async Task DuplicateNameIsAConflict()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        await CreateConditionAsync("Fever");

        using var response = await PostAsync(client, token, ConditionsPath, new { name = "fever", description = "Again", sampleCodes = Array.Empty<string>() });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.nameAlreadyUsed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task StaleConditionUpdateIsAConflict()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var conditionId = await CreateConditionAsync("Fever");
        using var first = await PutAsync(client, token, $"{ConditionsPath}/{conditionId:D}",
            new { version = 1, name = "Chill", description = "Cold", sampleCodes = Array.Empty<string>() });

        using var response = await PutAsync(client, token, $"{ConditionsPath}/{conditionId:D}",
            new { version = 1, name = "Heat", description = "Hot", sampleCodes = Array.Empty<string>() });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.staleVersion"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ArchivedConditionOffersUnarchive()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var conditionId = await CreateConditionAsync("Fever");

        using var response = await PostAsync(client, token, $"{ConditionsPath}/{conditionId:D}/archive", new { });

        var document = await ReadAsync(response);
        Assert.Equal((true, "update-condition,unarchive-condition"),
            (document.Property("isArchived").GetBoolean(), string.Join(",", document.ActionNames())));
    }

    [Fact]
    public async Task CharacterLinksToItsConditions()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token);

        using var character = await GetAsync(client, token, $"{CharactersPath}/{characterId:D}");
        using var list = await GetAsync(client, token, CharactersPath);

        var listed = (await ReadAsync(list)).Root.GetProperty("entities")[0];
        Assert.Equal((AssignPath(characterId), AssignPath(characterId)),
            ((await ReadAsync(character)).LinkHref(SirenRelations.CharacterConditions),
                new SirenDocument(listed).LinkHref(SirenRelations.CharacterConditions)));
    }

    [Fact]
    public async Task NewCharacterHasNoConditionsAndLinksToTheCharacterAndCatalog()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token);

        using var response = await GetAsync(client, token, AssignPath(characterId));

        var document = await ReadAsync(response);
        Assert.Equal(
            (0, $"{CharactersPath}/{characterId:D}", ConditionsPath, "assign-condition,remove-condition"),
            (document.Property("conditions").GetArrayLength(), document.LinkHref(SirenRelations.Character),
                document.LinkHref(SirenRelations.Conditions), string.Join(",", document.ActionNames())));
    }

    [Fact]
    public async Task AssignedConditionIsShownWithItsDescriptionAndANewVersion()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token);
        var conditionId = await CreateConditionAsync("Fever");

        using var response = await PostAsync(client, token, AssignPath(characterId), new { version = 1, conditionId });

        var document = await ReadAsync(response);
        var condition = document.Property("conditions")[0];
        Assert.Equal(("Fever", "Fever description", 2L),
            (condition.GetProperty("name").GetString(), condition.GetProperty("description").GetString(),
                document.Property("version").GetInt64()));
    }

    [Fact]
    public async Task AssignmentAndRemovalAreRecordedOnTheCharacterWithTheAdministrator()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token);
        var conditionId = await CreateConditionAsync("Fever");
        using var assign = await PostAsync(client, token, AssignPath(characterId), new { version = 1, conditionId });
        using var remove = await PostAsync(client, token, RemovePath(characterId), new { version = 2, conditionId });

        var events = await factory.LoadStreamEventsAsync(characterId);

        var adminId = (await factory.LoadAccountDocumentsAsync()).Single().Id.ToString("D");
        Assert.Equal(
            ($"{nameof(CharacterConditionAssigned)}:{adminId},{nameof(CharacterConditionRemoved)}:{adminId}", 0),
            (string.Join(",", events.TakeLast(2).Select(stored => $"{stored.EventType.Name}:{stored.UserName}")),
                (await ReadAsync(remove)).Property("conditions").GetArrayLength()));
    }

    [Fact]
    public async Task AssigningTheSameConditionTwiceIsAConflict()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token);
        var conditionId = await CreateConditionAsync("Fever");
        using var first = await PostAsync(client, token, AssignPath(characterId), new { version = 1, conditionId });

        using var response = await PostAsync(client, token, AssignPath(characterId), new { version = 2, conditionId });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.conditionAlreadyAssigned"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ArchivedConditionCannotBeAssignedButStaysOnCharactersThatHaveIt()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var kira = await CreateCharacterAsync(client, token);
        var odo = await CreateCharacterAsync(client, token, "Odo");
        var conditionId = await CreateConditionAsync("Fever");
        using var first = await PostAsync(client, token, AssignPath(kira), new { version = 1, conditionId });
        await factory.Services.GetRequiredService<IConditionService>().ArchiveConditionAsync(conditionId, Token);

        using var response = await PostAsync(client, token, AssignPath(odo), new { version = 1, conditionId });
        using var kept = await GetAsync(client, token, AssignPath(kira));

        Assert.Equal((new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.conditionArchived"), true),
            (await ErrorAsync(response), (await ReadAsync(kept)).Property("conditions")[0].GetProperty("isArchived").GetBoolean()));
    }

    [Fact]
    public async Task UnknownConditionCannotBeAssigned()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token);

        using var response = await PostAsync(client, token, AssignPath(characterId), new { version = 1, conditionId = Guid.NewGuid() });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.unknownCondition"), await ErrorAsync(response));
    }

    [Fact]
    public async Task MissingConditionIdIsAValidationError()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token);

        using var response = await PostAsync(client, token, AssignPath(characterId), new { version = 1 });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RemovingAConditionTheCharacterDoesNotHaveIsAConflict()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token);
        var conditionId = await CreateConditionAsync("Fever");

        using var response = await PostAsync(client, token, RemovePath(characterId), new { version = 1, conditionId });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.conditionNotAssigned"), await ErrorAsync(response));
    }

    [Fact]
    public async Task OlderCharacterVersionIsAStaleChange()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token);
        var fever = await CreateConditionAsync("Fever");
        var rash = await CreateConditionAsync("Rash");
        using var first = await PostAsync(client, token, AssignPath(characterId), new { version = 1, conditionId = fever });

        using var response = await PostAsync(client, token, AssignPath(characterId), new { version = 1, conditionId = rash });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.staleVersion"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ConcurrentAssignmentsFromTheSameVersionSaveOnlyOne()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token);
        var fever = await CreateConditionAsync("Fever");
        var rash = await CreateConditionAsync("Rash");
        var service = factory.Services.GetRequiredService<ICharacterConditionService>();

        var results = await Task.WhenAll(
            service.AssignConditionAsync(characterId, 1, fever, Token),
            service.AssignConditionAsync(characterId, 1, rash, Token));

        Assert.Equal(
            ("StaleVersion,Succeeded", 1),
            (string.Join(",", results.Select(result => result.Outcome.ToString()).Order()),
                (await service.GetCharacterConditionsAsync(characterId, Token))!.Conditions.Count));
    }

    [Fact]
    public async Task ArchivedCharacterCanStillBeGivenAndRelievedOfConditions()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token);
        using var retired = await PutAsync(client, token, $"{CharactersPath}/{characterId:D}",
            new { version = 1, name = "Kira", experiencePoints = 0, status = "retired", hasDefaultNetwork = true, networkIds = Array.Empty<Guid>() });
        using var archived = await PostAsync(client, token, $"{CharactersPath}/{characterId:D}/archive", new { });
        var conditionId = await CreateConditionAsync("Fever");
        var version = (await ReadAsync(archived)).Property("version").GetInt64();

        using var assign = await PostAsync(client, token, AssignPath(characterId), new { version, conditionId });
        using var remove = await PostAsync(client, token, RemovePath(characterId), new { version = version + 1, conditionId });

        Assert.Equal((true, HttpStatusCode.OK, HttpStatusCode.OK),
            ((await ReadAsync(archived)).Property("isArchived").GetBoolean(), assign.StatusCode, remove.StatusCode));
    }

    [Fact]
    public async Task UnknownCharacterHasNoConditions()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await GetAsync(client, token, AssignPath(Guid.NewGuid()));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private static string AssignPath(Guid characterId) => $"{CharactersPath}/{characterId:D}/conditions";

    private static string RemovePath(Guid characterId) => $"{AssignPath(characterId)}/remove";

    private async Task<Guid> CreateConditionAsync(string name) =>
        (await factory.Services.GetRequiredService<IConditionService>()
            .CreateConditionAsync(new ConditionDefinition(name, $"{name} description"), Token)).Value!.ConditionId;

    private async Task<string> AdministratorTokenAsync(HttpClient client)
    {
        await factory.BootstrapAdministratorAsync();
        return await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
    }

    private static async Task<Guid> CreateCharacterAsync(HttpClient client, string token, string name = "Kira")
    {
        using var player = await PostAsync(client, token, PlayersPath, new { displayName = "Ann", type = "player" });
        var playerId = (await ReadAsync(player)).Property("playerId").GetGuid();
        using var character = await PostAsync(client, token, $"{PlayersPath}/{playerId:D}/characters", new { name, experiencePoints = 0 });
        return (await ReadAsync(character)).Property("characterId").GetGuid();
    }

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string token, string path) =>
        AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, path, token);

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, string token, string path, object body) =>
        AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post, path, token, body);

    private static Task<HttpResponseMessage> PutAsync(HttpClient client, string token, string path, object body) =>
        AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Put, path, token, body);

    private static async Task<SirenDocument> ReadAsync(HttpResponseMessage response) =>
        new(JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token)).RootElement.Clone());

    private static async Task<ErrorSnapshot> ErrorAsync(HttpResponseMessage response) =>
        new(response.StatusCode, (await ReadAsync(response)).Property("code").GetString());

    private sealed record ErrorSnapshot(HttpStatusCode Status, string? Code);

    private sealed record SirenDocument(JsonElement Root)
    {
        public JsonElement Property(string name) => Root.GetProperty("properties").GetProperty(name);

        public string LinkHref(string rel) =>
            Root.GetProperty("links").EnumerateArray()
                .Where(link => link.GetProperty("rel").EnumerateArray().Any(value => value.GetString() == rel))
                .Select(link => link.GetProperty("href").GetString())
                .FirstOrDefault() ?? throw new InvalidOperationException($"No {rel} link.");

        public string?[] ActionNames() =>
            Root.TryGetProperty("actions", out var actions)
                ? actions.EnumerateArray().Select(action => action.GetProperty("name").GetString()).ToArray()
                : [];
    }
}
