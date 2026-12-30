using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels.Players;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Players;

public sealed class PlayerRosterViewModelTests
{
    private const string NetworksPath = "/api/v1/networks";

    [Fact]
    public async Task LoadListsPlayersWithNumbersAndTags()
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        api.AddPlayer("Bob", isActive: false);
        var roster = CreateRoster(api);

        await roster.LoadAsync();

        Assert.Equal(["#1 Ann", "#2 Bob (Inactive)"], roster.Players.Select(player => player.DisplayName));
    }

    [Fact]
    public async Task ReaderGetsNoChangeCommands()
    {
        var api = new FakePlayerApi { CanWrite = false };
        api.AddPlayer("Ann");
        var roster = CreateRoster(api);

        await roster.LoadAsync();

        Assert.False(roster.NewPlayerCommand.CanExecute(null));
    }

    [Theory]
    [InlineData(true, "#vex@core — Protection level: 3")]
    [InlineData(false, "#vex@core (closed) — Protection level: 3")]
    public async Task ReaderSeesTheLevelOfAnInbox(bool isOpen, string expected)
    {
        var roster = await RosterWithInboxesAsync(canWrite: false, ("Core", isOpen, 3));

        Assert.Equal(expected, roster.Characters.Single().InboxLevelsText);
    }

    [Fact]
    public async Task ReaderSeesTheLevelOfEveryInbox()
    {
        var roster = await RosterWithInboxesAsync(canWrite: false, ("Core", true, 3), ("Rim", true, 0));

        Assert.Equal(
            ["#vex@core — Protection level: 3", "#vex@rim — Protection level: 0"],
            roster.Characters.Single().InboxLevelsText!.Split(Environment.NewLine));
    }

    [Fact]
    public async Task ReaderSeesNoInboxLineWithoutAnInbox()
    {
        var roster = await RosterWithInboxesAsync(canWrite: false);

        Assert.False(roster.Characters.Single().HasInboxLevels);
    }

    [Fact]
    public async Task AdministratorFindsTheLevelOnlyInTheDialog()
    {
        var roster = await RosterWithInboxesAsync(canWrite: true, ("Core", true, 3));

        Assert.False(roster.Characters.Single().HasInboxLevels);
    }

    [Fact]
    public async Task ReaderSeesTheLevelWithoutTheNetworkWhenTheNetworksCannotBeRead()
    {
        var api = new FakePlayerApi { CanWrite = false };
        var vex = api.AddCharacter(api.AddPlayer("Ann"), "Vex");
        vex.Inboxes.Add(new FakeInbox(api.AddNetwork("Core").Id, "vex", true, 3));
        api.GetFailures[NetworksPath] = new HttpRequestException("Unreachable.");
        var roster = await LoadedRosterAsync(api);

        roster.SelectedPlayer = roster.Players.Single();

        Assert.Equal("#vex — Protection level: 3", roster.Characters.Single().InboxLevelsText);
    }

    [Fact]
    public async Task ReaderReadsTheNetworksOnceForLaterSearches()
    {
        var api = new FakePlayerApi { CanWrite = false };
        api.AddPlayer("Ann");
        var roster = await LoadedRosterAsync(api);
        var reads = NetworkReads(api);

        await roster.SearchPlayersCommand.ExecuteAsync();

        Assert.Equal(reads, NetworkReads(api));
    }

    [Fact]
    public async Task SearchReadsTheNetworksAgainAfterAFailure()
    {
        var api = new FakePlayerApi { CanWrite = false };
        api.AddPlayer("Ann");
        api.GetFailures[NetworksPath] = new HttpRequestException("Unreachable.");
        var roster = await LoadedRosterAsync(api);
        api.GetFailures.Clear();
        var reads = NetworkReads(api);

        await roster.SearchPlayersCommand.ExecuteAsync();

        Assert.True(NetworkReads(api) > reads);
    }

    [Fact]
    public async Task EndedSessionIsReportedWhenTheNetworksAreRead()
    {
        var api = new FakePlayerApi { CanWrite = false };
        api.AddPlayer("Ann");
        api.GetFailures[NetworksPath] = new ManagementApiException("errors.unauthorized", HttpStatusCode.Unauthorized);
        var roster = CreateRoster(api);
        var ended = 0;
        roster.SessionExpired += (_, _) => ended++;

        await roster.LoadAsync();

        Assert.Equal(1, ended);
    }

    private static int NetworkReads(FakePlayerApi api) =>
        api.Gets.Count(href => href.StartsWith(NetworksPath, StringComparison.Ordinal));

    private static async Task<PlayerRosterViewModel> RosterWithInboxesAsync(
        bool canWrite, params (string Network, bool IsOpen, int Level)[] inboxes)
    {
        var api = new FakePlayerApi { CanWrite = canWrite };
        var vex = api.AddCharacter(api.AddPlayer("Ann"), "Vex");
        foreach (var (network, isOpen, level) in inboxes)
        {
            vex.Inboxes.Add(new FakeInbox(api.AddNetwork(network).Id, "vex", isOpen, level));
        }

        var roster = CreateRoster(api);
        await roster.LoadAsync();
        roster.SelectedPlayer = roster.Players.Single();
        return roster;
    }

    [Fact]
    public async Task SelectingAPlayerListsTheirCharacters()
    {
        var api = new FakePlayerApi();
        var ann = api.AddPlayer("Ann");
        api.AddCharacter(ann, "Kira");
        api.AddCharacter(ann, "Vel", status: "dead");
        var roster = await LoadedRosterAsync(api);

        roster.SelectedPlayer = roster.Players[0];

        Assert.Equal(["#1 Kira (Active)", "#2 Vel (Dead)"], roster.Characters.Select(character => character.DisplayName));
    }

    [Fact]
    public async Task SearchSendsTheTextAsAQueryParameter()
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        api.AddPlayer("Bob");
        var roster = await LoadedRosterAsync(api);

        roster.PlayerSearch = "bo b";
        await roster.SearchPlayersCommand.ExecuteAsync();

        Assert.Contains("/api/v1/players?search=bo%20b", api.Gets);
    }

    [Fact]
    public async Task SearchShowsOnlyMatchingPlayers()
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        api.AddPlayer("Bob");
        var roster = await LoadedRosterAsync(api);

        roster.PlayerSearch = "bo";
        await roster.SearchPlayersCommand.ExecuteAsync();

        Assert.Equal(["Bob"], roster.Players.Select(player => player.Name));
    }

    [Fact]
    public async Task NextPageFollowsTheNextLink()
    {
        var api = new FakePlayerApi { PageSize = 1 };
        api.AddPlayer("Ann");
        api.AddPlayer("Bob");
        var roster = await LoadedRosterAsync(api);

        await roster.NextPlayersCommand.ExecuteAsync();

        Assert.Equal(new { Names = "Bob", Page = "Page 2 of 2 (2 in total)" },
            new { Names = string.Join(", ", roster.Players.Select(player => player.Name)), Page = roster.PlayerPage });
    }

    [Fact]
    public async Task NextPageDoesNotReloadTheFirstPage()
    {
        var api = new FakePlayerApi { PageSize = 1 };
        api.AddPlayer("Ann");
        api.AddPlayer("Bob");
        var roster = await LoadedRosterAsync(api);
        api.Gets.Clear();

        await roster.NextPlayersCommand.ExecuteAsync();

        Assert.DoesNotContain(FakePlayerApi.PlayersHref, api.Gets);
    }

    [Fact]
    public async Task SelectingAPlayerShowsTheFirstPageOfItsCharacters()
    {
        var roster = await RosterWithThreeCharactersAsync();

        Assert.Equal(new { Names = "Kira, Vel", Page = "Page 1 of 2 (3 in total)" },
            new { Names = string.Join(", ", roster.Characters.Select(character => character.Name)), Page = roster.CharacterPage });
    }

    [Fact]
    public async Task NextCharactersPageShowsThePlayersNextCharacters()
    {
        var roster = await RosterWithThreeCharactersAsync();

        await roster.NextCharactersCommand.ExecuteAsync();

        Assert.Equal(new { Names = "Odo", Page = "Page 2 of 2 (3 in total)" },
            new { Names = string.Join(", ", roster.Characters.Select(character => character.Name)), Page = roster.CharacterPage });
    }

    [Fact]
    public async Task PreviousCharactersPageGoesBackToThePlayersFirstPage()
    {
        var roster = await RosterWithThreeCharactersAsync();
        await roster.NextCharactersCommand.ExecuteAsync();

        await roster.PreviousCharactersCommand.ExecuteAsync();

        Assert.Equal("Kira, Vel", string.Join(", ", roster.Characters.Select(character => character.Name)));
    }

    [Fact]
    public async Task PlayerCharactersShowTheirPager()
    {
        var roster = await RosterWithThreeCharactersAsync();

        Assert.True(roster.HasCharacterPage);
    }

    [Fact]
    public async Task ChangingACharacterKeepsTheShownCharacterPage()
    {
        var roster = await RosterWithThreeCharactersAsync();
        await roster.NextCharactersCommand.ExecuteAsync();
        roster.SelectedCharacter = roster.Characters[0];

        await roster.RegenerateQrCommand.ExecuteAsync();

        Assert.Equal("Page 2 of 2 (3 in total)", roster.CharacterPage);
    }

    [Fact]
    public async Task ClearingACharacterSearchShowsThePlayersFirstPage()
    {
        var roster = await RosterWithThreeCharactersAsync();
        roster.CharacterSearch = "o";
        await roster.SearchCharactersCommand.ExecuteAsync();

        await roster.ClearCharacterSearchCommand.ExecuteAsync();

        Assert.Equal("Kira, Vel", string.Join(", ", roster.Characters.Select(character => character.Name)));
    }

    [Fact]
    public async Task NewPlayerSubmitsTheDialogValues()
    {
        var api = new FakePlayerApi();
        var dialogs = new FakePlayerDialogs
        {
            OnPlayerEditor = async editor =>
            {
                editor.Name = "Ann";
                editor.Email = "ann@example.org";
                editor.SelectedType = editor.Types[1];
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var roster = await LoadedRosterAsync(api, dialogs);

        await roster.NewPlayerCommand.ExecuteAsync();

        Assert.Equal(
            new Submission("create-player", """{"displayName":"Ann","email":"ann@example.org","type":"gameMaster"}"""),
            api.Submissions.Single());
    }

    [Fact]
    public async Task DeactivationAsksFirstAndRetiresTheCharacters()
    {
        var api = new FakePlayerApi();
        var ann = api.AddPlayer("Ann");
        api.AddCharacter(ann, "Kira");
        var dialogs = new FakePlayerDialogs();
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];

        await roster.TogglePlayerActiveCommand.ExecuteAsync();

        Assert.Equal(
            new { Asked = true, Characters = "#1 Kira (Retired)" },
            new
            {
                Asked = dialogs.LastConfirmation is not null,
                Characters = string.Join(", ", roster.Characters.Select(character => character.DisplayName))
            });
    }

    [Fact]
    public async Task DeclinedConfirmationChangesNothing()
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        var roster = await LoadedRosterAsync(api, new FakePlayerDialogs { ConfirmResult = false });
        roster.SelectedPlayer = roster.Players[0];

        await roster.TogglePlayerActiveCommand.ExecuteAsync();

        Assert.Empty(api.Submissions);
    }

    [Fact]
    public async Task ActivePlayerCannotBeArchived()
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        var roster = await LoadedRosterAsync(api);

        roster.SelectedPlayer = roster.Players[0];

        Assert.False(roster.TogglePlayerArchivedCommand.CanExecute(null));
    }

    [Fact]
    public async Task CharacterSearchListsMatchesWithTheirPlayer()
    {
        var api = new FakePlayerApi();
        api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        api.AddCharacter(api.AddPlayer("Bob"), "Kiran");
        var roster = await LoadedRosterAsync(api);

        roster.CharacterSearch = "kir";
        await roster.SearchCharactersCommand.ExecuteAsync();

        Assert.Equal(["#1 Kira — Ann (Active)", "#2 Kiran — Bob (Active)"], roster.Characters.Select(character => character.DisplayName));
    }

    [Fact]
    public async Task CharacterSearchSendsAStorageLabelAsTyped()
    {
        var api = new FakePlayerApi();
        var roster = await LoadedRosterAsync(api);

        roster.CharacterSearch = "#3f2a@core";
        await roster.SearchCharactersCommand.ExecuteAsync();

        Assert.Contains(api.Gets, href => href.Contains($"search={Uri.EscapeDataString("#3f2a@core")}", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("en", "Name, number or Storage label")]
    [InlineData("it", "Nome, numero o etichetta dell'Archivio")]
    public async Task CharacterSearchHintNamesStorageLabels(string locale, string expected)
    {
        var roster = await LoadedRosterAsync(new FakePlayerApi());
        roster.Locale = locale;

        Assert.Equal(expected, roster.CharacterSearchLabel);
    }

    [Theory]
    [InlineData("en", "Name or number")]
    [InlineData("it", "Nome o numero")]
    public async Task PlayerSearchHintNamesWhatItFinds(string locale, string expected)
    {
        var roster = await LoadedRosterAsync(new FakePlayerApi());
        roster.Locale = locale;

        Assert.Equal(expected, roster.PlayerSearchLabel);
    }

    [Fact]
    public async Task ClearingTheSearchShowsTheSelectedPlayersCharactersAgain()
    {
        var api = new FakePlayerApi();
        var ann = api.AddPlayer("Ann");
        api.AddCharacter(ann, "Kira");
        api.AddCharacter(api.AddPlayer("Bob"), "Kiran");
        var roster = await LoadedRosterAsync(api);
        roster.SelectedPlayer = roster.Players[0];
        roster.CharacterSearch = "kir";
        await roster.SearchCharactersCommand.ExecuteAsync();

        await roster.ClearCharacterSearchCommand.ExecuteAsync();

        Assert.Equal(["Kira"], roster.Characters.Select(character => character.Name));
    }

    [Fact]
    public async Task CharacterFoundByQrIsReloadedAfterItsIdentifierIsReplaced()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var roster = await LoadedRosterAsync(api);
        roster.QrIdentifierSearch = kira.QrIdentifier;
        await roster.FindByQrCommand.ExecuteAsync();
        roster.SelectedCharacter = roster.Characters.Single();

        await roster.RegenerateQrCommand.ExecuteAsync();

        Assert.Equal("Action completed.", roster.StatusMessage);
    }

    [Fact]
    public async Task QrLookupShowsTheCharacter()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var roster = await LoadedRosterAsync(api);

        roster.QrIdentifierSearch = kira.QrIdentifier;
        await roster.FindByQrCommand.ExecuteAsync();

        Assert.Equal(["#1 Kira — Ann (Active)"], roster.Characters.Select(character => character.DisplayName));
    }

    [Fact]
    public async Task MalformedQrIdentifierShowsTheError()
    {
        var api = new FakePlayerApi();
        var roster = await LoadedRosterAsync(api);

        roster.QrIdentifierSearch = "nope";
        await roster.FindByQrCommand.ExecuteAsync();

        Assert.Equal("This is not a valid QR identifier.", roster.StatusMessage);
    }

    [Fact]
    public async Task NewCharacterSubmitsStatValuesAndNewStats()
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        var rank = api.AddStat("Rank", "number");
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = async editor =>
            {
                editor.Name = "Kira";
                editor.ExperiencePoints = "120";
                editor.Stats[0].Value = "3";
                editor.AddNewStatCommand.Execute(null);
                editor.NewStats[0].Name = "Teaching";
                editor.NewStats[0].SelectedType = editor.NewStats[0].Types[1];
                editor.NewStats[0].Value = "adept";
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];

        await roster.NewCharacterCommand.ExecuteAsync();

        Assert.Equal(
            new Submission("create-character",
                $$"""{"name":"Kira","title":null,"species":null,"gender":null,"characterType":null,"experiencePoints":120,"kind":"pc","statValues":[{"number":3,"statId":"{{rank.Id}}"}],"newStats":[{"text":"adept","name":"Teaching","type":"text"}],"hasDefaultNetwork":true,"networkIds":[],"inboxes":[]}"""),
            api.Submissions.Single());
    }

    [Fact]
    public async Task NewCharacterDialogStartsEachStatAtItsDefault()
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        api.AddStat("Dark Side", "number").DefaultNumber = 5;
        api.AddStat("Teaching", "text").DefaultText = "adept";
        var dialogs = new FakePlayerDialogs();
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];

        await roster.NewCharacterCommand.ExecuteAsync();

        Assert.Equal(["5", "adept"], dialogs.LastCharacterEditor!.Stats.Select(stat => stat.Value));
    }

    [Fact]
    public async Task NewCharacterIsOffWhileThePlayersCharactersFailToLoad()
    {
        var api = new FakePlayerApi();
        var ann = api.AddPlayer("Ann");
        api.GetFailures[$"{FakePlayerApi.PlayersHref}/{ann.Id:D}/characters"] =
            new ManagementApiException("errors.internalServerError", HttpStatusCode.InternalServerError);
        var roster = await LoadedRosterAsync(api);

        roster.SelectedPlayer = roster.Players[0];

        Assert.False(roster.NewCharacterCommand.CanExecute(null));
    }

    [Fact]
    public async Task NewCharacterIsOffWhenTheNextPlayersCharactersFailToLoad()
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        var bob = api.AddPlayer("Bob");
        api.GetFailures[$"{FakePlayerApi.PlayersHref}/{bob.Id:D}/characters"] =
            new ManagementApiException("errors.internalServerError", HttpStatusCode.InternalServerError);
        var roster = await LoadedRosterAsync(api);
        roster.SelectedPlayer = roster.Players[0];

        roster.SelectedPlayer = roster.Players[1];

        Assert.False(roster.NewCharacterCommand.CanExecute(null));
    }

    [Fact]
    public async Task NewCharacterSaysWhenTheServerLeavesOutALinkItNeeds()
    {
        var api = new FakePlayerApi { LinksSpecies = false };
        api.AddPlayer("Ann");
        var roster = await LoadedRosterAsync(api);
        roster.SelectedPlayer = roster.Players[0];

        await roster.NewCharacterCommand.ExecuteAsync();

        Assert.Equal(
            "The server did not offer what this screen needs. Reload the screen; if this keeps happening, the server and this app may be different versions.",
            roster.StatusMessage);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("lots")]
    public async Task InvalidExperiencePointsShowTheErrorAndSendNothing(string points)
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        CharacterEditorViewModel? shown = null;
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = async editor =>
            {
                shown = editor;
                editor.Name = "Kira";
                editor.ExperiencePoints = points;
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];

        await roster.NewCharacterCommand.ExecuteAsync();

        Assert.Equal(
            new { Sent = 0, Error = (string?)"Enter experience points as a whole number of 0 or more." },
            new { Sent = api.Submissions.Count, Error = shown!.ErrorMessage });
    }

    [Fact]
    public async Task EditingADeadCharacterSendsItsDeathDate()
    {
        var api = new FakePlayerApi();
        api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = async editor =>
            {
                editor.SelectedStatus = editor.Statuses[2];
                editor.DeathDate = new DateTimeOffset(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];

        await roster.EditCharacterCommand.ExecuteAsync();

        var body = JsonDocument.Parse(api.Submissions.Single().Body!).RootElement;
        Assert.Equal(("dead", "2026-05-01", 1L),
            (body.GetProperty("status").GetString(), body.GetProperty("deathDate").GetString(), body.GetProperty("version").GetInt64()));
    }

    [Fact]
    public async Task StaleCharacterEditShowsTheConflictAndReloadsTheLatestValues()
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = async editor =>
            {
                kira.Name = "Kira Nerys";
                kira.Version = 2;
                editor.Name = "Kira N";
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];

        await roster.EditCharacterCommand.ExecuteAsync();

        var editor = dialogs.LastCharacterEditor!;
        Assert.Equal(
            new { Name = "Kira Nerys", Error = (string?)new JsonLocalizer().TranslateApiError("errors.staleVersion", "en") },
            new { editor.Name, Error = editor.ErrorMessage });
    }

    [Fact]
    public async Task ActiveCharacterCannotBeArchived()
    {
        var api = new FakePlayerApi();
        api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var roster = await LoadedRosterAsync(api);
        roster.SelectedPlayer = roster.Players[0];

        roster.SelectedCharacter = roster.Characters[0];

        Assert.False(roster.ToggleCharacterArchivedCommand.CanExecute(null));
    }

    [Fact]
    public async Task RetiredCharacterIsArchivedAfterConfirmation()
    {
        var api = new FakePlayerApi();
        api.AddCharacter(api.AddPlayer("Ann"), "Kira", status: "retired");
        var roster = await LoadedRosterAsync(api);
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];

        await roster.ToggleCharacterArchivedCommand.ExecuteAsync();

        Assert.Equal("archive-character", api.Submissions.Single().ActionName);
    }

    [Fact]
    public async Task NewQrIdentifierIsRequestedAfterConfirmation()
    {
        var api = new FakePlayerApi();
        api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var dialogs = new FakePlayerDialogs();
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];

        await roster.RegenerateQrCommand.ExecuteAsync();

        Assert.Equal(
            new { Action = "regenerate-qr-identifier", Asked = true },
            new { Action = api.Submissions.Single().ActionName, Asked = dialogs.LastConfirmation is not null });
    }

    [Fact]
    public async Task ExpiredSessionIsReported()
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        api.SubmitFailures["deactivate-player"] = new ManagementApiException("errors.unauthorized", HttpStatusCode.Unauthorized);
        var roster = await LoadedRosterAsync(api);
        var expired = false;
        roster.SessionExpired += (_, _) => expired = true;
        roster.SelectedPlayer = roster.Players[0];

        await roster.TogglePlayerActiveCommand.ExecuteAsync();

        Assert.True(expired);
    }

    private static PlayerRosterViewModel CreateRoster(FakePlayerApi api, FakePlayerDialogs? dialogs = null) =>
        new(api, new JsonLocalizer(), dialogs ?? new FakePlayerDialogs(), "http://localhost/api", "en", FakePlayerApi.PlayersHref);

    private static async Task<PlayerRosterViewModel> RosterWithThreeCharactersAsync(FakePlayerDialogs? dialogs = null)
    {
        var api = new FakePlayerApi { PageSize = 2 };
        var ann = api.AddPlayer("Ann");
        api.AddCharacter(ann, "Kira");
        api.AddCharacter(ann, "Vel");
        api.AddCharacter(ann, "Odo");
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];
        return roster;
    }

    private static async Task<PlayerRosterViewModel> LoadedRosterAsync(FakePlayerApi api, FakePlayerDialogs? dialogs = null)
    {
        var roster = CreateRoster(api, dialogs);
        await roster.LoadAsync();
        return roster;
    }
}
