using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.Views;
using SciFiLarpNetwork.Management.ViewModels.Players;
using SciFiLarpNetwork.Management.Views.Players;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Players;

/// <summary>The sign-in username of a character and removing its credentials (SPEC-45).</summary>
public sealed class CharacterSignInCredentialsTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task AdministratorsAndReadersSeeTheUserNameInTheList(bool canWrite)
    {
        var roster = await RosterAsync(new FakePlayerApi { CanWrite = canWrite });

        Assert.Equal("Sign-in username: kira", roster.Characters[0].SignInUserNameText);
    }

    [Fact]
    public async Task UserNameIsLabelledInItalian()
    {
        var roster = await RosterAsync(new FakePlayerApi(), locale: "it");

        Assert.Equal("Nome utente di accesso: kira", roster.Characters[0].SignInUserNameText);
    }

    [Fact]
    public async Task CharacterWithoutCredentialsShowsNoUserName()
    {
        var roster = await RosterAsync(new FakePlayerApi());

        Assert.False(roster.Characters[1].HasSignInUserName);
    }

    [Fact]
    public async Task CredentialsOfSeveralSelectedCharactersCannotBeRemoved()
    {
        var roster = await RosterAsync(new FakePlayerApi());

        roster.SelectedCharacters.Add(roster.Characters[0]);
        roster.SelectedCharacters.Add(roster.Characters[1]);

        Assert.False(roster.RemoveCredentialsCommand.CanExecute(null));
    }

    [Fact]
    public async Task RemovalIsOfferedWhenTheListShowsNoCredentials()
    {
        var roster = await RosterAsync(new FakePlayerApi());

        roster.SelectedCharacter = roster.Characters[1];

        Assert.True(roster.RemoveCredentialsCommand.CanExecute(null));
    }

    [Fact]
    public async Task CredentialsCreatedAfterTheListWasLoadedCanBeRemoved()
    {
        var api = new FakePlayerApi();
        var roster = await RosterAsync(api);
        roster.SelectedCharacter = roster.Characters[1];
        api.Characters.Single(character => character.Name == "Vel").SignInUserName = "thief";

        await roster.RemoveCredentialsCommand.ExecuteAsync();

        Assert.Equal("remove-credentials", api.Submissions.Single().ActionName);
    }

    [Fact]
    public async Task CharacterWithoutCredentialsAsksForNoConfirmation()
    {
        var dialogs = new FakePlayerDialogs();
        var roster = await RosterAsync(new FakePlayerApi(), dialogs);
        roster.SelectedCharacter = roster.Characters[1];

        await roster.RemoveCredentialsCommand.ExecuteAsync();

        Assert.Null(dialogs.LastConfirmation);
    }

    [Theory]
    [InlineData("en", "This character has no sign-in credentials.")]
    [InlineData("it", "Questo personaggio non ha credenziali di accesso.")]
    public async Task CharacterWithoutCredentialsIsReported(string locale, string expected)
    {
        var roster = await RosterAsync(new FakePlayerApi(), locale: locale);
        roster.SelectedCharacter = roster.Characters[1];

        await roster.RemoveCredentialsCommand.ExecuteAsync();

        Assert.Equal(expected, roster.StatusMessage);
    }

    [Fact]
    public async Task UserNameOfCredentialsAlreadyRemovedElsewhereDisappears()
    {
        var api = new FakePlayerApi();
        var roster = await RosterAsync(api);
        api.Characters.Single(character => character.Name == "Kira").SignInUserName = null;

        await roster.RemoveCredentialsCommand.ExecuteAsync();

        Assert.False(roster.Characters[0].HasSignInUserName);
    }

    [Fact]
    public async Task ReaderCannotRemoveCredentials()
    {
        var roster = await RosterAsync(new FakePlayerApi { CanWrite = false });

        Assert.False(roster.RemoveCredentialsCommand.CanExecute(null));
    }

    [Fact]
    public async Task RemovalIsConfirmedWithTheNameOfTheCharacter()
    {
        var dialogs = new FakePlayerDialogs();
        var roster = await RosterAsync(new FakePlayerApi(), dialogs);

        await roster.RemoveCredentialsCommand.ExecuteAsync();

        Assert.Equal(
            "Remove the sign-in credentials of \"Kira\"? Its username and password stop working at once.",
            dialogs.LastConfirmation?.Message);
    }

    [Fact]
    public async Task ConfirmedRemovalIsSubmitted()
    {
        var api = new FakePlayerApi();
        var roster = await RosterAsync(api);

        await roster.RemoveCredentialsCommand.ExecuteAsync();

        Assert.Equal("remove-credentials", api.Submissions.Single().ActionName);
    }

    [Fact]
    public async Task CancelledRemovalChangesNothing()
    {
        var api = new FakePlayerApi();
        var roster = await RosterAsync(api, new FakePlayerDialogs { ConfirmResult = false });

        await roster.RemoveCredentialsCommand.ExecuteAsync();

        Assert.Empty(api.Submissions);
    }

    [Fact]
    public async Task UserNameDisappearsAfterTheRemoval()
    {
        var roster = await RosterAsync(new FakePlayerApi());

        await roster.RemoveCredentialsCommand.ExecuteAsync();

        Assert.False(roster.Characters[0].HasSignInUserName);
    }

    [Fact]
    public async Task UserNameOfACharacterFoundByQrDisappearsAfterTheRemoval()
    {
        var api = new FakePlayerApi();
        var roster = await RosterFoundByQrAsync(api);

        await roster.RemoveCredentialsCommand.ExecuteAsync();

        Assert.False(roster.Characters.Single().HasSignInUserName);
    }

    [Fact]
    public async Task UserNameOfACharacterFoundByQrDisappearsWhenItWasRemovedElsewhere()
    {
        var api = new FakePlayerApi();
        var roster = await RosterFoundByQrAsync(api);
        api.Characters.Single(character => character.Name == "Kira").SignInUserName = null;

        await roster.RemoveCredentialsCommand.ExecuteAsync();

        Assert.False(roster.Characters.Single().HasSignInUserName);
    }

    [Fact]
    public async Task CharacterFoundByQrStaysSelectedAfterTheRemoval()
    {
        var roster = await RosterFoundByQrAsync(new FakePlayerApi());

        await roster.RemoveCredentialsCommand.ExecuteAsync();

        Assert.Same(roster.Characters.Single(), roster.SelectedCharacter);
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(1, false)]
    public Task CharacterDialogShowsTheUserNameOnlyWhenThereIsOne(int character, bool expected) => AvaloniaUi.Run(async () =>
    {
        var isShown = false;
        var dialogs = new FakePlayerDialogs
        {
            OnCharacterEditor = editor =>
            {
                var window = new CharacterEditorWindow(editor);
                window.Show();
                Dispatcher.UIThread.RunJobs();
                isShown = window.GetVisualDescendants().OfType<TextBlock>()
                    .Single(block => block.Text == "Sign-in username").IsEffectivelyVisible;
                window.Close();
                return Task.CompletedTask;
            }
        };
        var roster = await RosterAsync(new FakePlayerApi(), dialogs);
        roster.SelectedCharacter = roster.Characters[character];

        await roster.EditCharacterCommand.ExecuteAsync();

        Assert.Equal(expected, isShown);
    });

    /// <returns>A roster whose character list shows only Kira, found by QR identifier and selected.</returns>
    private static async Task<PlayerRosterViewModel> RosterFoundByQrAsync(FakePlayerApi api)
    {
        var roster = await RosterAsync(api);
        roster.QrIdentifierSearch = api.Characters.Single(character => character.Name == "Kira").QrIdentifier;
        await roster.FindByQrCommand.ExecuteAsync();
        roster.SelectedCharacter = roster.Characters.Single();
        return roster;
    }

    /// <returns>A roster with Kira, who has credentials, selected, and Vel, who has none.</returns>
    private static async Task<PlayerRosterViewModel> RosterAsync(
        FakePlayerApi api, FakePlayerDialogs? dialogs = null, string locale = "en")
    {
        var ann = api.AddPlayer("Ann");
        api.AddCharacter(ann, "Kira").SignInUserName = "kira";
        api.AddCharacter(ann, "Vel");
        var roster = new PlayerRosterViewModel(
            api, new JsonLocalizer(), dialogs ?? new FakePlayerDialogs(), "http://localhost/api", locale, FakePlayerApi.PlayersHref);
        await roster.LoadAsync();
        roster.SelectedPlayer = roster.Players[0];
        roster.SelectedCharacter = roster.Characters[0];
        return roster;
    }
}
