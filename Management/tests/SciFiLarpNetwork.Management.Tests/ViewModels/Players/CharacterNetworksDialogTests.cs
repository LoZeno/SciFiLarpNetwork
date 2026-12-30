using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.ViewModels.Players;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Players;

public sealed class CharacterNetworksDialogTests
{
    [Fact]
    public async Task NewCharacterStartsWithTheDefaultNetworkAndItsInboxTicked()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");

        var editor = await NewCharacterEditorAsync(api);

        Assert.Equal(["Core (Default): inbox"], Rows(editor));
    }

    [Theory]
    [InlineData("nonPlayer")]
    [InlineData("gameMaster")]
    [InlineData("senior")]
    public async Task NewCharacterOfAnyOtherPlayerTypeIsAnNpc(string playerType)
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann").Type = playerType;

        var editor = await NewCharacterEditorAsync(api);

        Assert.Equal("npc", editor.SelectedKind!.Name);
    }

    [Fact]
    public async Task NewCharacterOfAPlayerIsAPc()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");

        var editor = await NewCharacterEditorAsync(api);

        Assert.Equal("pc", editor.SelectedKind!.Name);
    }

    [Fact]
    public async Task PcCanAddOnlyEnabledNonDefaultNetworks()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");

        var editor = await NewCharacterEditorAsync(api);

        Assert.Equal(["Rim", "Belt"], editor.Networks.Addable.Select(network => network.Title));
    }

    [Fact]
    public async Task FirstGroupNetworkGetsTheInboxInsteadOfAnUntouchedNewDefaultInbox()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");
        var editor = await NewCharacterEditorAsync(api);

        AddNetwork(editor, "Rim");

        Assert.Equal(["Core (Default): no inbox", "Rim: inbox"], Rows(editor));
    }

    [Fact]
    public async Task FirstGroupNetworkKeepsADefaultInboxTheAdministratorTicked()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");
        var editor = await NewCharacterEditorAsync(api);
        editor.Networks.Rows[0].HasInbox = true;

        AddNetwork(editor, "Rim");

        Assert.Equal(["Core (Default): inbox", "Rim: inbox"], Rows(editor));
    }

    [Fact]
    public async Task FirstGroupNetworkKeepsASavedDefaultInbox()
    {
        var api = ApiWithNetworks();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.Inboxes.Add(new FakeInbox(Network(api, "Core").Id, "kira", IsOpen: true));
        var editor = await EditCharacterEditorAsync(api);

        AddNetwork(editor, "Rim");

        Assert.Equal(["Core (Default): inbox", "Rim: inbox"], Rows(editor));
    }

    [Fact]
    public async Task LaterGroupNetworkStartsWithoutAnInbox()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");
        var editor = await NewCharacterEditorAsync(api);
        AddNetwork(editor, "Rim");

        AddNetwork(editor, "Belt");

        Assert.Equal(["Core (Default): no inbox", "Rim: inbox", "Belt: no inbox"], Rows(editor));
    }

    [Fact]
    public async Task OneGroupNetworkShowsNoWarning()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");
        var editor = await NewCharacterEditorAsync(api);

        AddNetwork(editor, "Rim");

        Assert.False(editor.Networks.HasManyGroupNetworksWarning);
    }

    [Fact]
    public async Task SecondGroupNetworkShowsTheWarning()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");
        var editor = await NewCharacterEditorAsync(api);
        AddNetwork(editor, "Rim");

        AddNetwork(editor, "Belt");

        Assert.True(editor.Networks.HasManyGroupNetworksWarning);
    }

    [Fact]
    public async Task SecondTickedInboxShowsTheWarning()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");
        var editor = await NewCharacterEditorAsync(api);
        AddNetwork(editor, "Rim");

        editor.Networks.Rows[0].HasInbox = true;

        Assert.True(editor.Networks.HasManyInboxesWarning);
    }

    [Fact]
    public async Task OneTickedInboxShowsNoWarning()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");

        var editor = await NewCharacterEditorAsync(api);

        Assert.False(editor.Networks.HasManyInboxesWarning);
    }

    [Fact]
    public async Task WarningsAreTheApprovedTexts()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");

        var editor = await NewCharacterEditorAsync(api);

        Assert.Equal(
            ["Use more than one group network only if your setting really plays on it.",
             "Use more than one inbox only if your setting really plays on it."],
            [editor.ManyGroupNetworksWarning, editor.ManyInboxesWarning]);
    }

    [Fact]
    public async Task ItalianLabelsNameTheKindAndTheInbox()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");

        var editor = await NewCharacterEditorAsync(api, "it");

        Assert.Equal(
            ["PG o PNG", "Casella", "Usa più di una casella solo se la tua ambientazione ci gioca davvero."],
            [editor.KindLabel, editor.InboxLabel, editor.ManyInboxesWarning]);
    }

    [Fact]
    public async Task EnglishLabelsNameTheKindAndTheInbox()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");

        var editor = await NewCharacterEditorAsync(api);

        Assert.Equal(["PC or NPC", "Inbox", "Inbox name"], [editor.KindLabel, editor.InboxLabel, editor.InboxNameLabel]);
    }

    [Fact]
    public async Task PcCannotRemoveTheDefaultNetwork()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");

        var editor = await NewCharacterEditorAsync(api);

        Assert.False(editor.Networks.Rows[0].CanRemove);
    }

    [Fact]
    public async Task NpcCanRemoveTheDefaultNetwork()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann").Type = "nonPlayer";

        var editor = await NewCharacterEditorAsync(api);

        Assert.True(editor.Networks.Rows[0].CanRemove);
    }

    [Fact]
    public async Task NpcWithoutTheDefaultNetworkCanAddItBack()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann").Type = "nonPlayer";
        var editor = await NewCharacterEditorAsync(api);

        editor.Networks.Rows[0].RemoveCommand.Execute(null);

        Assert.Equal(["Core (Default)", "Rim", "Belt"], editor.Networks.Addable.Select(network => network.Title));
    }

    [Fact]
    public async Task NpcWithoutNetworksShowsTheNote()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann").Type = "nonPlayer";
        var editor = await NewCharacterEditorAsync(api);

        editor.Networks.Rows[0].RemoveCommand.Execute(null);

        Assert.True(editor.Networks.HasNoNetworks);
    }

    [Fact]
    public async Task BecomingAPcAddsTheDefaultNetworkBack()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann").Type = "nonPlayer";
        var editor = await NewCharacterEditorAsync(api);
        editor.Networks.Rows[0].RemoveCommand.Execute(null);

        editor.SelectedKind = editor.Kinds.Single(kind => kind.Name == "pc");

        Assert.Equal(["Core (Default): inbox"], Rows(editor));
    }

    [Fact]
    public async Task InboxNameFollowsTheCharacterName()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");
        var editor = await NewCharacterEditorAsync(api);

        editor.Name = "Vex Tarn";

        Assert.Equal("vex-tarn", editor.Networks.Rows[0].InboxName);
    }

    [Fact]
    public async Task TypedInboxNameNoLongerFollowsTheCharacterName()
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");
        var editor = await NewCharacterEditorAsync(api);
        editor.Networks.Rows[0].InboxName = "ghost";

        editor.Name = "Vex Tarn";

        Assert.Equal("ghost", editor.Networks.Rows[0].InboxName);
    }

    [Fact]
    public async Task LaterInboxStartsWithTheSavedInboxName()
    {
        var api = ApiWithNetworks();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.Inboxes.Add(new FakeInbox(Network(api, "Core").Id, "ghost", IsOpen: true));
        var editor = await EditCharacterEditorAsync(api);

        AddNetwork(editor, "Rim");

        Assert.Equal("ghost", editor.Networks.Rows[1].InboxName);
    }

    [Fact]
    public async Task ClosedSavedInboxKeepsItsNameAndCanBeRenamed()
    {
        var api = ApiWithNetworks();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.Inboxes.Add(new FakeInbox(Network(api, "Core").Id, "kira", IsOpen: false));

        var editor = await EditCharacterEditorAsync(api);

        Assert.Equal(
            new { Name = "kira", HasInbox = false, CanEdit = true },
            new { Name = editor.Networks.Rows[0].InboxName, editor.Networks.Rows[0].HasInbox, CanEdit = editor.Networks.Rows[0].CanEditInbox });
    }

    [Fact]
    public async Task StoredDisabledNetworkIsShownMarked()
    {
        var api = ApiWithNetworks();
        var old = api.AddNetwork("Old", isEnabled: false);
        api.AddCharacter(api.AddPlayer("Ann"), "Kira").NetworkIds = [old.Id];

        var editor = await EditCharacterEditorAsync(api);

        Assert.Equal(["Core (Default): no inbox", "Old (Disabled): no inbox"], Rows(editor));
    }

    [Fact]
    public async Task SaveSendsTheKindNetworksAndInboxes()
    {
        var api = ApiWithNetworks();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.Kind = "npc";
        var core = Network(api, "Core");
        var rim = Network(api, "Rim");
        kira.Inboxes.Add(new FakeInbox(core.Id, "kira", IsOpen: true));
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = async editor =>
            {
                AddNetwork(editor, "Rim");
                editor.Networks.Rows[0].RemoveCommand.Execute(null);
                editor.Networks.Rows[0].InboxName = "vex";
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];

        await roster.EditCharacterCommand.ExecuteAsync();

        Assert.EndsWith(
            $$""","kind":"npc","statValues":[],"newStats":[],"hasDefaultNetwork":false,"networkIds":["{{rim.Id}}"],"inboxes":[{"networkId":"{{rim.Id}}","isOpen":true,"name":"vex","protectionLevel":0}],"version":1,"status":"active","deathDate":null,"speciesEntryId":null,"characterTypeEntryId":null}""",
            api.Submissions.Single().Body);
    }

    [Fact]
    public async Task InboxShowsItsSavedLevel()
    {
        var api = ApiWithProtectedInbox();

        var editor = await EditCharacterEditorAsync(api);

        Assert.Equal(3, editor.Networks.Rows[0].ProtectionLevel);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnlyARowWithAnInboxTakesALevel(bool hasInbox)
    {
        var api = ApiWithNetworks();
        api.AddPlayer("Ann");
        var editor = await NewCharacterEditorAsync(api);

        editor.Networks.Rows[0].HasInbox = hasInbox;

        Assert.Equal(hasInbox, editor.Networks.Rows[0].CanEditInbox);
    }

    [Theory]
    [InlineData("pc", 5)]
    [InlineData("pc", 1)]
    [InlineData("pc", 0)]
    [InlineData("npc", 5)]
    public async Task SaveSendsTheLevelOfTheInbox(string kind, int level)
    {
        var api = ApiWithProtectedInbox(kind);

        await SaveWithLevelAsync(api, level);

        Assert.Contains($"\"name\":\"kira\",\"protectionLevel\":{level}}}", api.Submissions.Single().Body, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(-1.0)]
    [InlineData(1.5)]
    public async Task LevelThatIsNoWholeNumberOfZeroOrMoreIsNotSent(double? level)
    {
        var api = ApiWithProtectedInbox();

        await SaveWithLevelAsync(api, (decimal?)level);

        Assert.Empty(api.Submissions);
    }

    [Fact]
    public async Task InvalidLevelIsExplained()
    {
        var api = ApiWithProtectedInbox();

        var editor = await SaveWithLevelAsync(api, -1);

        Assert.Equal(new JsonLocalizer().TranslateApiError("errors.invalidProtectionLevel", "en"), editor.ErrorMessage);
    }

    [Fact]
    public async Task ConflictShowsTheNewLevelOfTheInbox()
    {
        var api = ApiWithProtectedInbox();

        var editor = await EditWithAsync(api, async editor =>
        {
            Encrypt(api, 7);
            await editor.SaveCommand.ExecuteAsync();
        });

        Assert.Equal(7, editor.Networks.Rows[0].ProtectionLevel);
    }

    [Fact]
    public async Task SaveAfterAConflictKeepsTheNewLevelOfTheInbox()
    {
        var api = ApiWithProtectedInbox();

        await EditWithAsync(api, async editor =>
        {
            Encrypt(api, 7);
            await editor.SaveCommand.ExecuteAsync();
            await editor.SaveCommand.ExecuteAsync();
        });

        Assert.Contains("\"protectionLevel\":7}", api.Submissions[^1].Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task SaveStillHasTheOldVersionWhenTheNetworksCouldNotBeReadAfterAConflict()
    {
        var api = ApiWithProtectedInbox();

        await EditWithAsync(api, async editor =>
        {
            Encrypt(api, 7);
            api.GetFailures["/api/v1/networks"] = new HttpRequestException("Unreachable.");
            await editor.SaveCommand.ExecuteAsync();
            api.GetFailures.Clear();
            await editor.SaveCommand.ExecuteAsync();
        });

        Assert.Equal(1, JsonElement.Parse(api.Submissions[^1].Body!).GetProperty("version").GetInt64());
    }

    [Fact]
    public async Task SaveAfterTalentsAndSkillsKeepsTheNewLevelOfTheInbox()
    {
        var api = ApiWithProtectedInbox();

        await EditWithAsync(
            api,
            async editor =>
            {
                Encrypt(api, 7);
                await editor.ManageSkillsCommand.ExecuteAsync();
                await editor.SaveCommand.ExecuteAsync();
            });

        Assert.Contains("\"protectionLevel\":7}", api.Submissions[^1].Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ChangedInboxIsToldAfterTalentsAndSkills()
    {
        var api = ApiWithProtectedInbox();

        var editor = await EditWithAsync(api, async editor =>
        {
            Encrypt(api, 7);
            await editor.ManageSkillsCommand.ExecuteAsync();
        });

        Assert.Equal(new JsonLocalizer().TranslateApiError("errors.staleVersion", "en"), editor.ErrorMessage);
    }

    [Fact]
    public async Task TypedLevelStaysAfterTalentsAndSkillsWhenNobodyChangedTheInbox()
    {
        var api = ApiWithProtectedInbox();

        var editor = await EditWithAsync(api, async editor =>
        {
            editor.Networks.Rows[0].ProtectionLevel = 5;
            await editor.ManageSkillsCommand.ExecuteAsync();
        });

        Assert.Equal(5, editor.Networks.Rows[0].ProtectionLevel);
    }

    /// <summary>The player encrypts the inbox while the dialog is open.</summary>
    private static void Encrypt(FakePlayerApi api, int level)
    {
        var kira = api.Characters.Single();
        kira.Inboxes[0] = kira.Inboxes[0] with { ProtectionLevel = level };
        kira.Version++;
    }

    /// <summary>Opens the dialog for Kira; the talents and skills window saves at once.</summary>
    private static async Task<CharacterEditorViewModel> EditWithAsync(
        FakePlayerApi api, Func<CharacterEditorViewModel, Task> use)
    {
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = use,
            OnCharacterSkills = skills => skills.SaveCommand.ExecuteAsync()
        };
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];
        await roster.EditCharacterCommand.ExecuteAsync();
        return dialogs.LastCharacterEditor!;
    }

    private static FakePlayerApi ApiWithProtectedInbox(string kind = "pc")
    {
        var api = ApiWithNetworks();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        kira.Kind = kind;
        kira.Inboxes.Add(new FakeInbox(Network(api, "Core").Id, "kira", IsOpen: true, ProtectionLevel: 3));
        return api;
    }

    private static async Task<CharacterEditorViewModel> SaveWithLevelAsync(FakePlayerApi api, decimal? level)
    {
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = async editor =>
            {
                editor.Networks.Rows[0].ProtectionLevel = level;
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];
        await roster.EditCharacterCommand.ExecuteAsync();
        return dialogs.LastCharacterEditor!;
    }

    private static FakePlayerApi ApiWithNetworks()
    {
        var api = new FakePlayerApi();
        api.AddNetwork("Core", isDefault: true);
        api.AddNetwork("Rim");
        api.AddNetwork("Belt");
        api.AddNetwork("Gone", isEnabled: false);
        return api;
    }

    private static FakeRosterNetwork Network(FakePlayerApi api, string name) =>
        api.Networks.Single(network => network.Name == name);

    private static void AddNetwork(CharacterEditorViewModel editor, string title)
    {
        editor.Networks.SelectedAddable = editor.Networks.Addable.Single(network => network.Title == title);
        editor.Networks.AddNetworkCommand.Execute(null);
    }

    private static string[] Rows(CharacterEditorViewModel editor) =>
        [.. editor.Networks.Rows.Select(row => $"{row.Title}: {(row.HasInbox ? "inbox" : "no inbox")}")];

    private static async Task<CharacterEditorViewModel> NewCharacterEditorAsync(FakePlayerApi api, string locale = "en")
    {
        var dialogs = new FakePlayerDialogs();
        var roster = await LoadedRosterAsync(api, dialogs, locale);
        roster.SelectedPlayer = roster.Players[0];
        await roster.NewCharacterCommand.ExecuteAsync();
        return dialogs.LastCharacterEditor!;
    }

    private static async Task<CharacterEditorViewModel> EditCharacterEditorAsync(FakePlayerApi api)
    {
        var dialogs = new FakePlayerDialogs();
        var roster = await LoadedRosterAsync(api, dialogs);
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];
        await roster.EditCharacterCommand.ExecuteAsync();
        return dialogs.LastCharacterEditor!;
    }

    private static async Task<PlayerRosterViewModel> LoadedRosterAsync(
        FakePlayerApi api,
        FakePlayerDialogs dialogs,
        string locale = "en")
    {
        var roster = new PlayerRosterViewModel(api, new JsonLocalizer(), dialogs, "http://localhost/api", locale,
            FakePlayerApi.PlayersHref);
        await roster.LoadAsync();
        return roster;
    }
}
