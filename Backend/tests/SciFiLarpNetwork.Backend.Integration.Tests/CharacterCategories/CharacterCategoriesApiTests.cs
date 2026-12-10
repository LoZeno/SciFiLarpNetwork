using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CharacterCategories;

[Collection("Backend database integration")]
public sealed class CharacterCategoriesApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string SpeciesPath = "/local/api/v1/species";
    private const string CharacterTypesPath = "/local/api/v1/character-types";
    private const string TalentsPath = "/local/api/v1/talents";
    private const string PlayersPath = "/local/api/v1/players";

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task VersionRootAdvertisesSpeciesToReaders()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await GetAsync(client, token, "/local/api/v1");

        Assert.Equal(SpeciesPath, (await ReadAsync(response)).LinkHref(SirenRelations.Species));
    }

    [Theory]
    [InlineData(SpeciesPath)]
    [InlineData(CharacterTypesPath)]
    public async Task AnonymousRequestCannotListEntries(string path)
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(path, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ReaderListsEntriesWithoutWriteActions()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await GetAsync(client, token, SpeciesPath);

        Assert.Equal(
            new { Status = HttpStatusCode.OK, Actions = "" },
            new { Status = response.StatusCode, Actions = string.Join(',', (await ReadAsync(response)).ActionNames()) });
    }

    [Theory]
    [InlineData(SpeciesPath, "create-species")]
    [InlineData(CharacterTypesPath, "create-character-type")]
    public async Task AdministratorSeesTheCreateAction(string path, string action)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await GetAsync(client, token, path);

        Assert.Equal([action], (await ReadAsync(response)).ActionNames());
    }

    [Fact]
    public async Task EachListLinksToTheOther()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var species = await GetAsync(client, token, SpeciesPath);
        using var characterTypes = await GetAsync(client, token, CharacterTypesPath);

        Assert.Equal(
            (CharacterTypesPath, SpeciesPath),
            ((await ReadAsync(species)).LinkHref(SirenRelations.CharacterTypes),
                (await ReadAsync(characterTypes)).LinkHref(SirenRelations.Species)));
    }

    [Fact]
    public async Task ReaderCannotCreateEntries()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await SendAsync(client, token, HttpMethod.Post, SpeciesPath, new { name = "Vulcan" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AdministratorCreatesACharacterTypeWithABaselineTalent()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var talentId = await CreateTalentAsync(client, token, "Empath");

        using var response = await SendAsync(client, token, HttpMethod.Post, CharacterTypesPath,
            new { name = "Counselor", talentLimit = 3, baselineTalentId = talentId });

        var entry = await ReadAsync(response);
        Assert.Equal(
            new { Status = HttpStatusCode.Created, Name = (string?)"Counselor", TalentLimit = 3, BaselineTalentName = (string?)"Empath" },
            new
            {
                Status = response.StatusCode,
                Name = entry.Property("name").GetString(),
                TalentLimit = entry.Property("talentLimit").GetInt32(),
                BaselineTalentName = entry.Property("baselineTalentName").GetString()
            });
    }

    [Fact]
    public async Task AdministratorCreatesASpeciesWithBaselineSkills()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var skillId = await CreateSkillAsync(client, token, "Training", isMultiPurchase: true);

        using var response = await SendAsync(client, token, HttpMethod.Post, SpeciesPath,
            new { name = "Vulcan", baselineSkills = new[] { new { skillId, count = 2 } } });

        var entry = await ReadAsync(response);
        var skill = entry.Property("baselineSkills")[0];
        Assert.Equal(
            (HttpStatusCode.Created, "Training", 2, skillId, 2),
            (response.StatusCode, skill.GetProperty("name").GetString(), skill.GetProperty("count").GetInt32(),
                entry.ActionField("update-species", "baselineSkills")[0].GetProperty("skillId").GetGuid(),
                entry.ActionField("update-species", "baselineSkills")[0].GetProperty("count").GetInt32()));
    }

    [Theory]
    [InlineData(SpeciesPath, "create-species", "name,baselineSkills")]
    [InlineData(CharacterTypesPath, "create-character-type", "name,talentLimit,baselineTalentId")]
    public async Task EachListOffersOnlyItsOwnFields(string path, string action, string fields)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await GetAsync(client, token, path);

        Assert.Equal(fields, string.Join(',', (await ReadAsync(response)).ActionFieldNames(action)));
    }

    [Fact]
    public async Task ASpeciesWithATalentLimitIsABadRequest()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendAsync(client, token, HttpMethod.Post, SpeciesPath, new { name = "Vulcan", talentLimit = 2 });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData(2, HttpStatusCode.BadRequest, "errors.invalidBaselineSkills")]
    [InlineData(0, HttpStatusCode.BadRequest, "errors.invalidBaselineSkills")]
    public async Task InvalidBaselineSkillCountIsABadRequest(int count, HttpStatusCode status, string code)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var skillId = await CreateSkillAsync(client, token, "Logic");

        using var response = await SendAsync(client, token, HttpMethod.Post, SpeciesPath,
            new { name = "Vulcan", baselineSkills = new[] { new { skillId, count } } });

        Assert.Equal(new ErrorSnapshot(status, code), await ErrorAsync(response));
    }

    [Fact]
    public async Task MissingBaselineSkillEntryIsABadRequest()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendAsync(client, token, HttpMethod.Post, SpeciesPath,
            new { name = "Vulcan", baselineSkills = new object?[] { null } });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UnknownBaselineSkillIsABadRequest()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendAsync(client, token, HttpMethod.Post, SpeciesPath,
            new { name = "Vulcan", baselineSkills = new[] { new { skillId = Guid.NewGuid(), count = 1 } } });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.unknownSkill"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ArchivedBaselineSkillIsAConflict()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var skillId = await CreateSkillAsync(client, token, "Logic");
        using (await SendAsync(client, token, HttpMethod.Post, $"/local/api/v1/skills/{skillId:D}/archive", new { }))
        {
        }

        using var response = await SendAsync(client, token, HttpMethod.Post, SpeciesPath,
            new { name = "Vulcan", baselineSkills = new[] { new { skillId, count = 1 } } });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.baselineSkillArchived"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SpeciesListLinksToTheSkills()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await GetAsync(client, token, SpeciesPath);

        Assert.Equal("/local/api/v1/skills", (await ReadAsync(response)).LinkHref(SirenRelations.Skills));
    }

    [Theory]
    [InlineData(100, "errors.invalidTalentLimit")]
    [InlineData(-1, "errors.invalidTalentLimit")]
    public async Task InvalidTalentLimitIsABadRequest(int talentLimit, string code)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendAsync(client, token, HttpMethod.Post, CharacterTypesPath, new { name = "Pilot", talentLimit });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, code), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnknownFieldIsABadRequest()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendAsync(client, token, HttpMethod.Post, SpeciesPath, new { name = "Vulcan", limit = 3 });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task UpdateWithoutAVersionIsABadRequest()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var entryId = await CreateEntryAsync(client, token, SpeciesPath, "Vulcan");

        using var response = await SendAsync(client, token, HttpMethod.Put, $"{SpeciesPath}/{entryId:D}", new { name = "Vulcans" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UpdatedEntryOffersUnarchiveOnceArchived()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var entryId = await CreateEntryAsync(client, token, SpeciesPath, "Vulcan");

        using var updated = await SendAsync(client, token, HttpMethod.Put, $"{SpeciesPath}/{entryId:D}",
            new { version = 1, name = "Vulcans", baselineSkills = Array.Empty<object>() });
        using var archived = await SendAsync(client, token, HttpMethod.Post, $"{SpeciesPath}/{entryId:D}/archive", new { });

        Assert.Equal(
            new { Name = (string?)"Vulcans", Actions = "update-species,unarchive-species" },
            new
            {
                Name = (await ReadAsync(updated)).Property("name").GetString(),
                Actions = string.Join(',', (await ReadAsync(archived)).ActionNames())
            });
    }

    [Fact]
    public async Task SpeciesIsNotFoundAmongCharacterTypes()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var entryId = await CreateEntryAsync(client, token, SpeciesPath, "Vulcan");

        using var response = await GetAsync(client, token, $"{CharacterTypesPath}/{entryId:D}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task OtherListSegmentIsNotFound()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await GetAsync(client, token, "/local/api/v1/genders");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task CharacterShowsItsSpeciesAndCharacterTypeByName()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await CreateCharacterAsync(client, token, new { name = "Kira", experiencePoints = 0, species = "Vulcan", characterType = "Pilot" });

        var character = await ReadAsync(response);
        Assert.Equal(
            ("Vulcan", "Pilot", false),
            (character.Property("species").GetProperty("name").GetString(),
                character.Property("characterType").GetProperty("name").GetString(),
                character.Property("species").GetProperty("isArchived").GetBoolean()));
    }

    [Fact]
    public async Task UpdateActionCarriesTheShownEntries()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await CreateCharacterAsync(client, token, new { name = "Kira", experiencePoints = 0, species = "Vulcan", characterType = "Pilot" });

        var character = await ReadAsync(response);
        Assert.Equal(
            (character.Property("species").GetProperty("entryId").GetGuid(), character.Property("characterType").GetProperty("entryId").GetGuid()),
            (character.ActionField("update-character", "speciesEntryId").GetGuid(),
                character.ActionField("update-character", "characterTypeEntryId").GetGuid()));
    }

    [Fact]
    public async Task RenamedSpeciesIsKeptWhenTheUpdateSendsItsEntry()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        using var created = await CreateCharacterAsync(client, token, new { name = "Kira", experiencePoints = 0, species = "Humn" });
        var character = await ReadAsync(created);
        var speciesId = character.Property("species").GetProperty("entryId").GetGuid();
        using (await SendAsync(client, token, HttpMethod.Put, $"{SpeciesPath}/{speciesId:D}", new { version = 1, name = "Human" }))
        {
        }

        using var response = await SendAsync(client, token, HttpMethod.Put, character.SelfHref(),
            new
            {
                version = character.Property("version").GetInt64(),
                name = "Kira",
                species = "Humn",
                speciesEntryId = speciesId,
                experiencePoints = 0,
                status = "active",
                hasDefaultNetwork = true,
                networkIds = Array.Empty<Guid>()
            });

        Assert.Equal((HttpStatusCode.OK, "Human"),
            (response.StatusCode, (await ReadAsync(response)).Property("species").GetProperty("name").GetString()));
    }

    [Fact]
    public async Task ArchivedSpeciesNameIsAConflict()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var entryId = await CreateEntryAsync(client, token, SpeciesPath, "Vulcan");
        using (await SendAsync(client, token, HttpMethod.Post, $"{SpeciesPath}/{entryId:D}/archive", new { }))
        {
        }

        using var response = await CreateCharacterAsync(client, token, new { name = "Kira", experiencePoints = 0, species = "Vulcan" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.speciesArchived"), await ErrorAsync(response));
    }

    [Fact]
    public async Task TalentOffersItsPrerequisiteFields()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var speciesId = await CreateEntryAsync(client, token, SpeciesPath, "Vulcan");
        var logicId = await CreateTalentAsync(client, token, "Logic");

        using var response = await SendAsync(client, token, HttpMethod.Post, TalentsPath,
            new { name = "Mind meld", speciesIds = new[] { speciesId }, prerequisiteGroups = new[] { new[] { logicId } } });

        var talent = await ReadAsync(response);
        Assert.Equal(
            (speciesId, logicId, 0),
            (talent.Property("speciesIds")[0].GetGuid(), talent.Property("prerequisiteGroups")[0][0].GetGuid(),
                talent.Property("characterTypeIds").GetArrayLength()));
    }

    private async Task<string> AdministratorTokenAsync(HttpClient client)
    {
        await factory.BootstrapAdministratorAsync();
        return await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
    }

    private async Task<string> ReaderTokenAsync(HttpClient client)
    {
        await factory.CreateReaderAccountAsync(client);
        return await AdministratorAuthenticationFactory.SignInReaderAsync(client);
    }

    private static async Task<Guid> CreateEntryAsync(HttpClient client, string token, string path, string name)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, path, new { name });
        response.EnsureSuccessStatusCode();
        return (await ReadAsync(response)).Property("entryId").GetGuid();
    }

    private static async Task<Guid> CreateTalentAsync(HttpClient client, string token, string name)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, TalentsPath, new { name });
        response.EnsureSuccessStatusCode();
        return (await ReadAsync(response)).Property("talentId").GetGuid();
    }

    private static async Task<Guid> CreateSkillAsync(HttpClient client, string token, string name, bool isMultiPurchase = false)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, "/local/api/v1/skills",
            new { name, cost = 1, isMultiPurchase });
        response.EnsureSuccessStatusCode();
        return (await ReadAsync(response)).Property("skillId").GetGuid();
    }

    private static async Task<HttpResponseMessage> CreateCharacterAsync(HttpClient client, string token, object character)
    {
        using var player = await SendAsync(client, token, HttpMethod.Post, PlayersPath, new { displayName = "Ann", type = "player" });
        var playerId = (await ReadAsync(player)).Property("playerId").GetGuid();
        return await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/characters", character);
    }

    private static Task<HttpResponseMessage> GetAsync(HttpClient client, string token, string path) =>
        AdministratorAuthenticationFactory.SendAuthorizedAsync(client, HttpMethod.Get, path, token);

    private static Task<HttpResponseMessage> SendAsync(HttpClient client, string token, HttpMethod method, string path, object body) =>
        AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, method, path, token, body);

    private static async Task<SirenDocument> ReadAsync(HttpResponseMessage response) =>
        new(JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).RootElement.Clone());

    private static async Task<ErrorSnapshot> ErrorAsync(HttpResponseMessage response) =>
        new(response.StatusCode, (await ReadAsync(response)).Property("code").GetString());

    private sealed record ErrorSnapshot(HttpStatusCode Status, string? Code);

    private sealed record SirenDocument(JsonElement Root)
    {
        public JsonElement Property(string name) => Root.GetProperty("properties").GetProperty(name);

        public string? LinkHref(string rel) =>
            Root.GetProperty("links").EnumerateArray()
                .Single(link => link.GetProperty("rel").EnumerateArray().Any(value => value.GetString() == rel))
                .GetProperty("href").GetString();

        public JsonElement ActionField(string action, string field) =>
            Root.GetProperty("actions").EnumerateArray()
                .Single(candidate => candidate.GetProperty("name").GetString() == action)
                .GetProperty("fields").EnumerateArray()
                .Single(candidate => candidate.GetProperty("name").GetString() == field)
                .GetProperty("value");

        public IEnumerable<string?> ActionFieldNames(string action) =>
            Root.GetProperty("actions").EnumerateArray()
                .Single(candidate => candidate.GetProperty("name").GetString() == action)
                .GetProperty("fields").EnumerateArray()
                .Select(field => field.GetProperty("name").GetString());

        public string SelfHref() =>
            Root.GetProperty("links").EnumerateArray()
                .Single(link => link.GetProperty("rel").EnumerateArray().Any(value => value.GetString() == "self"))
                .GetProperty("href").GetString()!;

        public string?[] ActionNames() =>
            Root.TryGetProperty("actions", out var actions)
                ? actions.EnumerateArray().Select(action => action.GetProperty("name").GetString()).ToArray()
                : [];
    }
}
