using System.Net;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Players;

[Collection("Players database")]
public sealed class PlayerApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string PlayersPath = "/local/api/v1/players";
    private const string CharactersPath = "/local/api/v1/characters";
    private const string StatsPath = "/local/api/v1/character-stats";
    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task VersionRootAdvertisesPlayersToReaders()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await GetAsync(client, token, "/local/api/v1");

        Assert.Equal(PlayersPath, (await ReadAsync(response)).LinkHref(SirenRelations.Players));
    }

    [Fact]
    public async Task VersionRootNamesThePlayersEntryPlayersAndCharacters()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await GetAsync(client, token, "/local/api/v1");

        Assert.Equal("Players and Characters", (await ReadAsync(response)).LinkTitle(SirenRelations.Players));
    }

    [Fact]
    public async Task PlayerLinksToItsPagedCharacters()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");

        using var response = await GetAsync(client, token, $"{PlayersPath}/{playerId:D}");

        Assert.Equal($"{PlayersPath}/{playerId:D}/characters", (await ReadAsync(response)).LinkHref(SirenRelations.Characters));
    }

    [Fact]
    public async Task PlayerAndCharacterLinkToTheSpeciesAndCharacterTypesTheDialogSuggests()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");
        var characterId = await CreateCharacterAsync(client, token, playerId, "Kira");

        using var player = await GetAsync(client, token, $"{PlayersPath}/{playerId:D}");
        using var character = await GetAsync(client, token, $"{CharactersPath}/{characterId:D}");

        var playerLinks = await ReadAsync(player);
        var characterLinks = await ReadAsync(character);
        Assert.Equal(
            "/local/api/v1/species,/local/api/v1/character-types,/local/api/v1/species,/local/api/v1/character-types",
            string.Join(',',
                playerLinks.LinkHref(SirenRelations.Species),
                playerLinks.LinkHref(SirenRelations.CharacterTypes),
                characterLinks.LinkHref(SirenRelations.Species),
                characterLinks.LinkHref(SirenRelations.CharacterTypes)));
    }

    [Fact]
    public async Task PlayerResourceEmbedsNoCharacters()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");
        await CreateCharacterAsync(client, token, playerId, "Kira");

        using var response = await GetAsync(client, token, $"{PlayersPath}/{playerId:D}");

        Assert.False((await ReadAsync(response)).Root.TryGetProperty("entities", out _));
    }

    [Fact]
    public async Task PlayerCharactersPageListsThePlayersCharacters()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var ann = await CreatePlayerAsync(client, token, "Ann");
        var bob = await CreatePlayerAsync(client, token, "Bob");
        await CreateCharacterAsync(client, token, ann, "Kira");
        await CreateCharacterAsync(client, token, bob, "Odo");
        await CreateCharacterAsync(client, token, ann, "Vel");

        using var response = await GetAsync(client, token, $"{PlayersPath}/{ann:D}/characters");

        Assert.Equal(["Kira", "Vel"], (await ReadAsync(response)).EntityValues("name"));
    }

    [Fact]
    public async Task UnknownPlayerHasNoCharactersPage()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await GetAsync(client, token, $"{PlayersPath}/{Guid.NewGuid():D}/characters");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AnonymousRequestCannotListPlayers()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(PlayersPath, TestContext.Current.CancellationToken);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ReaderSeesOnlyTheSearchAndPrintActions()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await GetAsync(client, token, PlayersPath);

        Assert.Equal(
            "search-players,search-characters,find-character-by-qr,print-character-cards",
            string.Join(',', (await ReadAsync(response)).ActionNames()));
    }

    [Fact]
    public async Task AdministratorAlsoSeesTheCreatePlayerAction()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await GetAsync(client, token, PlayersPath);

        Assert.Contains("create-player", (await ReadAsync(response)).ActionNames());
    }

    [Fact]
    public async Task ReaderCannotCreatePlayers()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await SendAsync(client, token, HttpMethod.Post, PlayersPath, new { displayName = "Ann", type = "player" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AdministratorCreatesAPlayer()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendAsync(client, token, HttpMethod.Post, PlayersPath,
            new { displayName = " Ann ", type = "gameMaster" });
        var player = await ReadAsync(response);

        Assert.Equal(
            new { Status = HttpStatusCode.Created, Number = 1, Name = (string?)"Ann", Type = (string?)"gameMaster", PlayerStatus = (string?)"active" },
            new
            {
                Status = response.StatusCode,
                Number = player.Property("number").GetInt32(),
                Name = player.Property("displayName").GetString(),
                Type = player.Property("type").GetString(),
                PlayerStatus = player.Property("status").GetString()
            });
    }

    [Fact]
    public async Task UnknownPlayerTypeIsAValidationError()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendAsync(client, token, HttpMethod.Post, PlayersPath, new { displayName = "Ann", type = "boss" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task InvalidEmailReturnsItsStableCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendAsync(client, token, HttpMethod.Post, PlayersPath,
            new { displayName = "Ann", email = "not an email", type = "player" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidEmail"), await ErrorAsync(response));
    }

    [Fact]
    public async Task NotesWithANullCharacterReturnItsStableCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendAsync(client, token, HttpMethod.Post, PlayersPath,
            new { displayName = "Ann", notes = "a\0b", type = "player" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidNotes"), await ErrorAsync(response));
    }

    [Fact]
    public async Task StalePlayerEditReturnsTheStaleVersionCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");
        using var first = await SendAsync(client, token, HttpMethod.Put, $"{PlayersPath}/{playerId:D}",
            new { version = 1, displayName = "Ann B", type = "player" });

        using var response = await SendAsync(client, token, HttpMethod.Put, $"{PlayersPath}/{playerId:D}",
            new { version = 1, displayName = "Ann C", type = "player" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.staleVersion"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ActivePlayerAdvertisesEditCharacterCreationAndDeactivation()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");

        using var response = await GetAsync(client, token, $"{PlayersPath}/{playerId:D}");

        Assert.Equal("update-player,create-character,deactivate-player", string.Join(',', (await ReadAsync(response)).ActionNames()));
    }

    [Fact]
    public async Task InactivePlayerAdvertisesActivationAndArchiving()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");

        using var response = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/deactivate", new { });

        Assert.Equal("update-player,activate-player,archive-player", string.Join(',', (await ReadAsync(response)).ActionNames()));
    }

    [Fact]
    public async Task ArchivingAnActivePlayerReturnsItsStableCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");

        using var response = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/archive", new { });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.playerNotInactive"), await ErrorAsync(response));
    }

    [Fact]
    public async Task SearchQueryFiltersThePlayers()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        await CreatePlayerAsync(client, token, "Ann");
        await CreatePlayerAsync(client, token, "Bob");

        using var response = await GetAsync(client, token, $"{PlayersPath}?search=bo");

        Assert.Equal("Bob", string.Join(',', (await ReadAsync(response)).EntityValues("displayName")));
    }

    [Fact]
    public async Task SinglePageHasNoPreviousOrNextLink()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        await CreatePlayerAsync(client, token, "Ann");

        using var response = await GetAsync(client, token, PlayersPath);
        var page = await ReadAsync(response);

        Assert.Equal(
            new { Previous = (string?)null, Next = (string?)null, Last = (string?)PlayersPath },
            new
            {
                Previous = page.LinkHrefOrNull(SirenRelations.Previous),
                Next = page.LinkHrefOrNull(SirenRelations.Next),
                Last = page.LinkHrefOrNull(SirenRelations.Last)
            });
    }

    [Fact]
    public async Task LaterPageLinksBackKeepingTheSearchAndFilter()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        for (var index = 0; index < 51; index++)
        {
            await CreatePlayerAsync(client, token, $"Ana B {index}");
        }

        using var response = await GetAsync(client, token, $"{PlayersPath}?search=a+b&includeArchived=true&page=2");

        Assert.Equal($"{PlayersPath}?search=a%20b&includeArchived=true",
            (await ReadAsync(response)).LinkHrefOrNull(SirenRelations.Previous));
    }

    [Fact]
    public async Task PageZeroIsAValidationError()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await GetAsync(client, token, $"{PlayersPath}?page=0");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task AdministratorCreatesACharacterForAPlayer()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");

        using var response = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/characters",
            new { name = "Kira", experiencePoints = 120, newStats = new[] { new { name = "Rank", type = "number", number = 2 } } });
        var character = await ReadAsync(response);

        Assert.Equal(
            new { Status = HttpStatusCode.Created, Name = (string?)"Kira", Points = 120, CharacterStatus = (string?)"active", Stats = 1 },
            new
            {
                Status = response.StatusCode,
                Name = character.Property("name").GetString(),
                Points = character.Property("experiencePoints").GetInt32(),
                CharacterStatus = character.Property("status").GetString(),
                Stats = character.Property("stats").GetArrayLength()
            });
    }

    [Fact]
    public async Task CharacterCreationCannotSetAStatus()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");

        using var response = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/characters",
            new { name = "Kira", experiencePoints = 0, status = "dead" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData("{\"version\":1,\"name\":\"Kira\",\"status\":\"retired\"}")]
    [InlineData("{\"version\":1,\"name\":\"Kira\",\"experiencePoints\":40}")]
    [InlineData("{\"version\":1,\"name\":\"Kira\",\"experiencePoints\":40,\"status\":\"active\",\"networkIds\":[]}")]
    [InlineData("{\"version\":1,\"name\":\"Kira\",\"experiencePoints\":40,\"status\":\"active\",\"hasDefaultNetwork\":true}")]
    [InlineData("{\"version\":1,\"name\":\"Kira\",\"experiencePoints\":40,\"status\":\"active\",\"hasDefaultNetwork\":true,\"networkIds\":null}")]
    public async Task CharacterEditWithoutARequiredFieldIsAValidationError(string body)
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token, await CreatePlayerAsync(client, token, "Ann"), "Kira");

        using var response = await SendAsync(client, token, HttpMethod.Put, $"{CharactersPath}/{characterId:D}",
            JsonSerializer.Deserialize<JsonElement>(body));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task PlayerEditWithoutTypeIsAValidationError()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");

        using var response = await SendAsync(client, token, HttpMethod.Put, $"{PlayersPath}/{playerId:D}",
            new { version = 1, displayName = "Ann B" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.validation"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ActiveCharacterAdvertisesEditAndNewQrButNotArchiving()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token, await CreatePlayerAsync(client, token, "Ann"), "Kira");

        using var response = await GetAsync(client, token, $"{CharactersPath}/{characterId:D}");

        Assert.Equal("update-character,regenerate-qr-identifier", string.Join(',', (await ReadAsync(response)).ActionNames()));
    }

    [Fact]
    public async Task DeadCharacterAdvertisesArchiving()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token, await CreatePlayerAsync(client, token, "Ann"), "Kira");

        using var response = await SendAsync(client, token, HttpMethod.Put, $"{CharactersPath}/{characterId:D}",
            new
            {
                version = 1,
                name = "Kira",
                experiencePoints = 0,
                status = "dead",
                deathDate = "2026-05-01",
                hasDefaultNetwork = true,
                networkIds = Array.Empty<Guid>()
            });

        Assert.Equal("update-character,regenerate-qr-identifier,archive-character", string.Join(',', (await ReadAsync(response)).ActionNames()));
    }

    [Fact]
    public async Task DisabledNetworkReturnsItsStableCode()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");
        using var network = await SendAsync(client, token, HttpMethod.Post, "/local/api/v1/networks", new { code = "rim", name = "Rim", theme = "blue", protectionLevel = 1 });
        var networkId = (await ReadAsync(network)).Property("networkId").GetGuid();
        using var disabled = await SendAsync(client, token, HttpMethod.Post, $"/local/api/v1/networks/{networkId:D}/disable", new { });

        using var response = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/characters",
            new { name = "Kira", experiencePoints = 0, networkIds = new[] { networkId } });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.disabledNetworkNotSelectable"), await ErrorAsync(response));
    }

    [Fact]
    public async Task AdministratorCreatesACharacterWithAnInbox()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");
        var networkId = await CreateNetworkAsync(client, token, "rim");

        using var response = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/characters",
            new
            {
                name = "Kira",
                experiencePoints = 0,
                kind = "npc",
                networkIds = new[] { networkId },
                inboxes = new[] { new { networkId, isOpen = true, name = "Vex-Tarn" } }
            });
        var character = await ReadAsync(response);

        Assert.Equal(
            new { Kind = (string?)"npc", NetworkIds = $"[\"{networkId:D}\"]", InboxName = (string?)"vex-tarn", IsOpen = true },
            new
            {
                Kind = character.Property("kind").GetString(),
                NetworkIds = character.Property("networkIds").GetRawText(),
                InboxName = character.Property("inboxes")[0].GetProperty("name").GetString(),
                IsOpen = character.Property("inboxes")[0].GetProperty("isOpen").GetBoolean()
            });
    }

    [Fact]
    public async Task ReaderSeesTheKindNetworksAndInboxesButNoActions()
    {
        using var client = factory.CreateClient();
        var readerToken = await ReaderTokenAsync(client);
        var token = await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
        var playerId = await CreatePlayerAsync(client, token, "Ann");
        var networkId = await CreateNetworkAsync(client, token, "rim");
        using var created = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/characters",
            new
            {
                name = "Kira",
                experiencePoints = 0,
                networkIds = new[] { networkId },
                inboxes = new[] { new { networkId, isOpen = true, name = "kira" } }
            });
        var characterId = (await ReadAsync(created)).Property("characterId").GetGuid();

        using var response = await GetAsync(client, readerToken, $"{CharactersPath}/{characterId:D}");
        var character = await ReadAsync(response);

        Assert.Equal(
            new { Kind = (string?)"pc", HasDefault = true, Inboxes = 1, Actions = 0 },
            new
            {
                Kind = character.Property("kind").GetString(),
                HasDefault = character.Property("hasDefaultNetwork").GetBoolean(),
                Inboxes = character.Property("inboxes").GetArrayLength(),
                Actions = character.ActionNames().Length
            });
    }

    [Fact]
    public async Task CharacterEditOffersTheKindNetworkAndInboxFields()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token, await CreatePlayerAsync(client, token, "Ann"), "Kira");

        using var response = await GetAsync(client, token, $"{CharactersPath}/{characterId:D}");

        Assert.Superset(
            new HashSet<string?> { "kind", "hasDefaultNetwork", "networkIds", "inboxes" },
            (await ReadAsync(response)).ActionFieldNames("update-character").ToHashSet());
    }

    [Fact]
    public async Task InvalidInboxNameReturnsItsStableCodeAndSavesNothing()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");
        var networkId = await CreateNetworkAsync(client, token, "rim");

        using var response = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/characters",
            new
            {
                name = "Kira",
                experiencePoints = 0,
                networkIds = new[] { networkId },
                inboxes = new[] { new { networkId, isOpen = true, name = "no spaces" } }
            });
        using var characters = await GetAsync(client, token, $"{PlayersPath}/{playerId:D}/characters");

        Assert.Equal(
            new { Error = new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidInboxName"), Saved = 0 },
            new { Error = await ErrorAsync(response), Saved = (await ReadAsync(characters)).Root.GetProperty("entities").GetArrayLength() });
    }

    [Fact]
    public async Task UsedInboxNameReturnsAConflict()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");
        var networkId = await CreateNetworkAsync(client, token, "rim");
        var body = new
        {
            name = "Kira",
            experiencePoints = 0,
            networkIds = new[] { networkId },
            inboxes = new[] { new { networkId, isOpen = true, name = "kira" } }
        };
        using var first = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/characters", body);

        using var response = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/characters", body);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.inboxNameAlreadyUsed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task NetworkListSaysHowManyCharactersKeepTheDefault()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");
        var networkId = await CreateNetworkAsync(client, token, "core");
        using var made = await SendAsync(client, token, HttpMethod.Post, $"/local/api/v1/networks/{networkId:D}/make-default", new { });
        using var created = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/characters",
            new { name = "Kira", experiencePoints = 0, inboxes = new[] { new { networkId, isOpen = true, name = "kira" } } });

        using var response = await GetAsync(client, token, "/local/api/v1/networks");

        Assert.Equal(1, (await ReadAsync(response)).Property("charactersKeepingDefault").GetInt32());
    }

    [Fact]
    public async Task CharacterSearchListsMatchesAcrossPlayers()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        await CreateCharacterAsync(client, token, await CreatePlayerAsync(client, token, "Ann"), "Kira");
        await CreateCharacterAsync(client, token, await CreatePlayerAsync(client, token, "Bob"), "Kiran");

        using var response = await GetAsync(client, token, $"{CharactersPath}?search=kir");

        Assert.Equal("Kira,Kiran", string.Join(',', (await ReadAsync(response)).EntityValues("name")));
    }

    [Fact]
    public async Task QrLookupFindsTheCharacter()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var characterId = await CreateCharacterAsync(client, token, await CreatePlayerAsync(client, token, "Ann"), "Kira");
        using var character = await GetAsync(client, token, $"{CharactersPath}/{characterId:D}");
        var identifier = (await ReadAsync(character)).Property("qrIdentifier").GetString();

        using var response = await GetAsync(client, token, $"{CharactersPath}/by-qr?identifier={identifier}");

        Assert.Equal(characterId, (await ReadAsync(response)).Property("characterId").GetGuid());
    }

    [Fact]
    public async Task MalformedQrIdentifierReturnsItsStableCode()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await GetAsync(client, token, $"{CharactersPath}/by-qr?identifier=nope");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidQrIdentifier"), await ErrorAsync(response));
    }

    [Fact]
    public async Task VersionRootOffersCharacterStatsInTheNavigation()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await GetAsync(client, token, "/local/api/v1");

        Assert.Equal(StatsPath, (await ReadAsync(response)).LinkHref(SirenRelations.Navigation, SirenRelations.CharacterStats));
    }

    [Fact]
    public async Task StatListNamesEveryStatType()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await GetAsync(client, token, StatsPath);

        Assert.Equal("number=Number,text=Text", string.Join(',', (await ReadAsync(response)).Property("statTypes").EnumerateArray()
            .Select(type => $"{type.GetProperty("name").GetString()}={type.GetProperty("title").GetString()}")));
    }

    [Fact]
    public async Task AdministratorSeesStatRenameAndArchiveActions()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        var playerId = await CreatePlayerAsync(client, token, "Ann");
        using var created = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/characters",
            new { name = "Kira", experiencePoints = 0, newStats = new[] { new { name = "Rank", type = "text", text = "high" } } });
        using var stats = await GetAsync(client, token, StatsPath);
        var statHref = (await ReadAsync(stats)).FirstEntityHref();

        using var response = await GetAsync(client, token, statHref);

        Assert.Equal("rename-character-stat,archive-character-stat", string.Join(',', (await ReadAsync(response)).ActionNames()));
    }

    [Fact]
    public async Task StatListOffersEachStatsActionsToAdministrators()
    {
        using var client = factory.CreateClient();
        var token = await AdministratorTokenAsync(client);
        await CreateStatAsync(client, token);

        using var stats = await GetAsync(client, token, StatsPath);

        Assert.Equal("rename-character-stat,archive-character-stat", FirstEntityActionNames(await ReadAsync(stats)));
    }

    [Fact]
    public async Task StatListOffersNoStatActionsToReaders()
    {
        using var client = factory.CreateClient();
        var token = await ReaderTokenAsync(client);
        await CreateStatAsync(client, await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1"));

        using var stats = await GetAsync(client, token, StatsPath);

        Assert.Equal(string.Empty, FirstEntityActionNames(await ReadAsync(stats)));
    }

    private static async Task CreateStatAsync(HttpClient client, string token)
    {
        var playerId = await CreatePlayerAsync(client, token, "Ann");
        using var created = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/characters",
            new { name = "Kira", experiencePoints = 0, newStats = new[] { new { name = "Rank", type = "text", text = "high" } } });
        created.EnsureSuccessStatusCode();
    }

    private static string FirstEntityActionNames(SirenDocument collection) =>
        string.Join(",", new SirenDocument(collection.Root.GetProperty("entities")[0]).ActionNames());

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

    private static async Task<Guid> CreatePlayerAsync(HttpClient client, string token, string name)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, PlayersPath, new { displayName = name, type = "player" });
        response.EnsureSuccessStatusCode();
        return (await ReadAsync(response)).Property("playerId").GetGuid();
    }

    private static async Task<Guid> CreateCharacterAsync(HttpClient client, string token, Guid playerId, string name)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, $"{PlayersPath}/{playerId:D}/characters",
            new { name, experiencePoints = 0 });
        response.EnsureSuccessStatusCode();
        return (await ReadAsync(response)).Property("characterId").GetGuid();
    }

    private static async Task<Guid> CreateNetworkAsync(HttpClient client, string token, string code)
    {
        using var response = await SendAsync(client, token, HttpMethod.Post, "/local/api/v1/networks", new { code, name = code, theme = "blue", protectionLevel = 1 });
        response.EnsureSuccessStatusCode();
        return (await ReadAsync(response)).Property("networkId").GetGuid();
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

        public string LinkHref(string rel) => LinkHrefOrNull(rel) ?? throw new InvalidOperationException($"No {rel} link.");

        public string? LinkHref(params string[] rels) =>
            Root.GetProperty("links").EnumerateArray()
                .Where(link => rels.All(rel => link.GetProperty("rel").EnumerateArray().Any(value => value.GetString() == rel)))
                .Select(link => link.GetProperty("href").GetString())
                .FirstOrDefault();

        public string? LinkHrefOrNull(string rel) =>
            Root.TryGetProperty("links", out var links)
                ? links.EnumerateArray()
                    .Where(link => link.GetProperty("rel").EnumerateArray().Any(value => value.GetString() == rel))
                    .Select(link => link.GetProperty("href").GetString())
                    .FirstOrDefault()
                : null;

        public string? LinkTitle(string rel) =>
            Root.GetProperty("links").EnumerateArray()
                .Single(link => link.GetProperty("rel").EnumerateArray().Any(value => value.GetString() == rel))
                .GetProperty("title").GetString();

        public string FirstEntityHref() => Root.GetProperty("entities")[0].GetProperty("href").GetString()!;

        public string?[] ActionNames() =>
            Root.TryGetProperty("actions", out var actions)
                ? actions.EnumerateArray().Select(action => action.GetProperty("name").GetString()).ToArray()
                : [];

        public string?[] ActionFieldNames(string action) =>
            Root.GetProperty("actions").EnumerateArray()
                .Single(candidate => candidate.GetProperty("name").GetString() == action)
                .GetProperty("fields").EnumerateArray()
                .Select(field => field.GetProperty("name").GetString())
                .ToArray();

        public string?[] EntityValues(string property) =>
            Root.GetProperty("entities").EnumerateArray()
                .Select(entity => entity.GetProperty("properties").GetProperty(property).GetString())
                .ToArray();
    }
}
