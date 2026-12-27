using SciFiLarpNetwork.Management.Tests.ViewModels.News;
using SciFiLarpNetwork.Management.Tests.ViewModels.CardTemplates;
using SciFiLarpNetwork.Management.Tests.ViewModels.LarpEvents;
using System.Net;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.Players.Refusals;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Settings;
using SciFiLarpNetwork.Management.Tests.ViewModels.Messages;
using SciFiLarpNetwork.Management.Tests.ViewModels.Networks;
using SciFiLarpNetwork.Management.Tests.ViewModels.Players;
using SciFiLarpNetwork.Management.Tests.ViewModels.Skills;
using SciFiLarpNetwork.Management.ViewModels;
using SciFiLarpNetwork.Management.ViewModels.Players;
using SciFiLarpNetwork.Management.Views;
using SciFiLarpNetwork.Management.Views.Players;

namespace SciFiLarpNetwork.Management.Tests.Views;

public sealed class PlayerRosterWindowTests
{
    [Fact]
    public Task MainWindowShowsThePlayersScreenWhenItsEntryIsSelected() => AvaloniaUi.Run(async () =>
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        var viewModel = new MainWindowViewModel(
            api,
            new NullSettingsStore(),
            new JsonLocalizer(),
            new FakeCatalogDialogs(),
            new FakeNetworkDialogs(),
            new FakePlayerDialogs(),
            new FakeCardTemplateDialogs(),
            new FakeLarpEventDialogs(),
            new FakeMessageDialogs(), new FakeNewsDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Items.FakeItemDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Substances.FakeSubstanceDialogs(), new SciFiLarpNetwork.Management.Tests.ViewModels.Datapads.FakeDatapadDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeConditionDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeEventPrintDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeAdministratorAccountDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeDeviceDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeGameSettingsDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeWorkbenchProductDialogs(), new SciFiLarpNetwork.Management.Tests.TestDoubles.FakeHackingPlugDialogs(),
            new ManagementSettings());
        var window = new MainWindow(viewModel);
        window.Show();
        await viewModel.ConnectCommand.ExecuteAsync();

        viewModel.SelectedNavigationItem = viewModel.NavigationItems[0];
        Dispatcher.UIThread.RunJobs();

        Assert.True(window.GetVisualDescendants().OfType<PlayerRosterView>().Single().IsEffectivelyVisible);
        window.Close();
    });

    [Fact]
    public Task CharacterDialogHidesTheStatusForANewCharacter() => AvaloniaUi.Run(async () =>
    {
        var api = new FakePlayerApi();
        api.AddPlayer("Ann");
        api.AddStat("Rank", "number");
        CharacterEditorWindow? shown = null;
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = editor =>
            {
                shown = new CharacterEditorWindow(editor);
                shown.Show();
                Dispatcher.UIThread.RunJobs();
                return Task.CompletedTask;
            }
        };
        var roster = new PlayerRosterViewModel(api, new JsonLocalizer(), dialogs, "http://localhost/api", "en", FakePlayerApi.PlayersHref);
        await roster.LoadAsync();
        roster.SelectedPlayer = roster.Players[0];

        await roster.NewCharacterCommand.ExecuteAsync();

        var statusLabel = shown!.GetVisualDescendants().OfType<TextBlock>().Single(block => block.Text == "Status");
        Assert.False(statusLabel.IsEffectivelyVisible);
        shown!.Close();
    });

    [Fact]
    public Task CharacterDialogKeepsRoomForItsFieldsUnderALongRefusal() => AvaloniaUi.Run(async () =>
    {
        var api = new FakePlayerApi();
        api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        api.SubmitFailures["update-character"] = new ManagementApiException("errors.talentPrerequisitesLost", HttpStatusCode.Conflict,
            affectedEntries: [.. Enumerable.Range(1, 40).Select(number => new AffectedEntry(Guid.NewGuid(), $"Talent {number}", [new UnmetRequirement("talent", ["Logic"])]))]);
        CharacterEditorWindow? shown = null;
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = async editor =>
            {
                shown = new CharacterEditorWindow(editor);
                shown.Height = shown.MinHeight;
                shown.Show();
                await editor.SaveCommand.ExecuteAsync();
                Dispatcher.UIThread.RunJobs();
            }
        };
        var roster = new PlayerRosterViewModel(api, new JsonLocalizer(), dialogs, "http://localhost/api", "en", FakePlayerApi.PlayersHref);
        await roster.LoadAsync();
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];

        await roster.EditCharacterCommand.ExecuteAsync();

        var fields = shown!.GetVisualDescendants().OfType<ScrollViewer>().Single(viewer => viewer.Parent == shown!.Content);
        Assert.InRange(fields.Bounds.Height, 150, 520);
        shown!.Close();
    });

    [Fact]
    public Task SkillsWindowGivesOnlyTheRefusedSkillARedBorder() => AvaloniaUi.Run(async () =>
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var pilot = api.AddTalent("Pilot");
        var flying = api.AddSkill("Flying", 0, pilot);
        var aces = api.AddSkill("Aces", 0, pilot);
        kira.TalentIds = [pilot.Id];
        kira.Purchases = [new FakePurchase(flying.Id, pilot.Id, 1, null), new FakePurchase(aces.Id, pilot.Id, 1, null)];
        api.SubmitFailures["save-character-skills"] = new ManagementApiException(
            "errors.prerequisitesNotMet", HttpStatusCode.Conflict, affectedEntries: [new AffectedEntry(aces.Id, "Aces", [])]);
        CharacterSkillsWindow? shown = null;
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = editor => editor.ManageSkillsCommand.ExecuteAsync(),
            OnCharacterSkills = async skills =>
            {
                shown = new CharacterSkillsWindow(skills);
                shown.Show();
                await skills.SaveCommand.ExecuteAsync();
                Dispatcher.UIThread.RunJobs();
            }
        };
        var roster = new PlayerRosterViewModel(api, new JsonLocalizer(), dialogs, "http://localhost/api", "en", FakePlayerApi.PlayersHref);
        await roster.LoadAsync();
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];

        await roster.EditCharacterCommand.ExecuteAsync();

        var redRows = shown!.GetVisualDescendants().OfType<Border>()
            .Where(border => border.Classes.Contains("entry") &&
                             IsRed(border.BorderBrush))
            .Select(border => (border.DataContext as CharacterSkillRowViewModel)?.Title);
        Assert.Equal(["Aces"], redRows);
        shown!.Close();
    });

    [Fact]
    public Task SkillsWindowDropdownsWriteOnlyUnmetNamesInRed() => AvaloniaUi.Run(async () =>
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var pilot = api.AddTalent("Pilot");
        var medic = api.AddTalent("Medic");
        api.AddTalent("Surgeon").PrerequisiteGroups = [[medic.Id]];
        var hacking = api.AddSkill("Hacking I", 0, pilot);
        api.AddSkill("Hacking II", 0, pilot).PrerequisiteGroups = [[hacking.Id]];
        kira.TalentIds = [pilot.Id];
        List<string?> open = [];
        List<string?> closed = [];
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = editor => editor.ManageSkillsCommand.ExecuteAsync(),
            OnCharacterSkills = skills =>
            {
                var window = new CharacterSkillsWindow(skills);
                window.Show();
                Dispatcher.UIThread.RunJobs();
                foreach (var dropdown in window.GetVisualDescendants().OfType<ComboBox>().ToList())
                {
                    dropdown.IsDropDownOpen = true;
                    Dispatcher.UIThread.RunJobs();
                    open.AddRange(dropdown.GetRealizedContainers().SelectMany(RedTexts));
                    dropdown.IsDropDownOpen = false;
                    dropdown.SelectedIndex = 1;
                    Dispatcher.UIThread.RunJobs();
                    closed.AddRange(RedTexts(dropdown));
                }

                window.Close();
                return Task.CompletedTask;
            }
        };
        var roster = new PlayerRosterViewModel(api, new JsonLocalizer(), dialogs, "http://localhost/api", "en", FakePlayerApi.PlayersHref);
        await roster.LoadAsync();
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];

        await roster.EditCharacterCommand.ExecuteAsync();

        string[] unmet = ["Surgeon (requirements not met)", "Hacking II — Pilot (0 points) (requirements not met)"];
        Assert.Equal((string.Join('|', unmet), string.Join('|', unmet)), (string.Join('|', open), string.Join('|', closed)));
    });

    [Fact]
    public Task SkillsWindowShowsTheOutOfDateRowsAndHidesRemoveOnBaselines() => AvaloniaUi.Run(async () =>
    {
        var api = new FakePlayerApi();
        var kira = api.AddCharacter(api.AddPlayer("Ann"), "Kira");
        var empath = api.AddTalent("Empath");
        var telepathy = api.AddTalent("Telepathy");
        var logic = api.AddSkill("Logic", 5, empath);
        kira.Baselines =
        [
            new FakeBaseline("species", "Vulcan", null, null, [new FakeBaselineSkill(logic.Id, 1)], []),
            new FakeBaseline("characterType", "Counselor", empath.Id, telepathy.Id)
        ];
        CharacterSkillsWindow? shown = null;
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = editor => editor.ManageSkillsCommand.ExecuteAsync(),
            OnCharacterSkills = skills =>
            {
                shown = new CharacterSkillsWindow(skills);
                shown.Show();
                Dispatcher.UIThread.RunJobs();
                return Task.CompletedTask;
            }
        };
        var roster = new PlayerRosterViewModel(api, new JsonLocalizer(), dialogs, "http://localhost/api", "en", FakePlayerApi.PlayersHref);
        await roster.LoadAsync();
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];

        await roster.EditCharacterCommand.ExecuteAsync();

        var texts = shown!.GetVisualDescendants().OfType<TextBlock>().Where(block => block.IsEffectivelyVisible).Select(block => block.Text).ToList();
        var removeButtons = shown!.GetVisualDescendants().OfType<Button>()
            .Count(button => button.Content as string == "Remove" && button.IsEffectivelyVisible);
        Assert.Equal(
            new { OutOfDate = true, Baseline = true, BaselineSkill = true, VisibleRemove = 0 },
            new
            {
                OutOfDate = texts.Contains("Character type now gives: Telepathy") && texts.Contains("Species now gives no baseline skills"),
                Baseline = texts.Contains("Empath (Baseline)"),
                BaselineSkill = texts.Contains("Baseline skills from Vulcan") && texts.Contains("Logic (Baseline)"),
                VisibleRemove = removeButtons
            });
        shown!.Close();
    });

    [Fact]
    public Task StatsScreenShowsTheStats() => AvaloniaUi.Run(async () =>
    {
        var api = new FakePlayerApi();
        api.AddStat("Rank", "number");
        var stats = new CharacterStatsViewModel(api, new JsonLocalizer(), new FakePlayerDialogs(), "http://localhost/api", "en", FakePlayerApi.StatsHref);
        await stats.LoadAsync();
        var window = new Window { Content = new CharacterStatsScreenView { DataContext = stats } };

        window.Show();
        Dispatcher.UIThread.RunJobs();

        Assert.Contains(window.GetVisualDescendants().OfType<TextBlock>(), block => block.Text == "Rank (Number)");
        window.Close();
    });

    [Fact]
    public Task SelectingSeveralCharactersInTheListSelectsThemForPrinting() => AvaloniaUi.Run(async () =>
    {
        var api = new FakePlayerApi();
        var ann = api.AddPlayer("Ann");
        api.AddCharacter(ann, "Kira");
        api.AddCharacter(ann, "Vel");
        var roster = new PlayerRosterViewModel(api, new JsonLocalizer(), new FakePlayerDialogs(), "http://localhost/api", "en",
            FakePlayerApi.PlayersHref);
        await roster.LoadAsync();
        roster.SelectedPlayer = roster.Players[0];
        var window = new Window { Content = new PlayerRosterView { DataContext = roster } };
        window.Show();
        Dispatcher.UIThread.RunJobs();
        var characterList = window.GetVisualDescendants().OfType<ListBox>()
            .Single(list => ReferenceEquals(list.ItemsSource, roster.Characters));

        characterList.SelectAll();

        Assert.Equal(roster.Characters, roster.SelectedCharacters);
        window.Close();
    });

    private static IEnumerable<string?> RedTexts(Control control) =>
        control.GetVisualDescendants().OfType<TextBlock>().Where(block => IsRed(block.Foreground)).Select(block => block.Text);

    private static bool IsRed(IBrush? brush) =>
        brush is ISolidColorBrush { Color: { A: 255, R: > 150, G: < 100, B: < 100 } };
}
