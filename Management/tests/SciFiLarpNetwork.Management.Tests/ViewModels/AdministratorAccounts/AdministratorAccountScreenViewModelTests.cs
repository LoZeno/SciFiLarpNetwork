using System.Globalization;
using System.Net;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Localization;
using SciFiLarpNetwork.Management.Tests.TestDoubles;
using SciFiLarpNetwork.Management.ViewModels.AdministratorAccounts;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.AdministratorAccounts;

public sealed class AdministratorAccountScreenViewModelTests
{
    private const string NewPassword = "new-account-password-1";

    [Fact]
    public async Task LoadListsEachAccountWithItsRoleAndCreationTime()
    {
        var created = new DateTimeOffset(2026, 12, 1, 9, 30, 0, TimeSpan.Zero);
        var api = new FakeAdministratorAccountApi();
        api.AddAccount("operator", AdministratorRoles.Administrator, created);
        api.AddAccount("auditor", AdministratorRoles.Reader, created);
        var screen = CreateScreen(api);

        await screen.LoadAsync();

        var time = created.ToLocalTime().ToString("g", CultureInfo.CurrentCulture);
        Assert.Equal(
            [("auditor", "Reader", time), ("operator", "Administrator", time)],
            screen.Accounts.Select(account => (account.UserName, account.RoleTitle, account.CreatedAt)));
    }

    [Fact]
    public async Task ItalianShowsItalianRoleNames()
    {
        var api = new FakeAdministratorAccountApi();
        api.AddAccount("auditor", AdministratorRoles.Reader);
        api.AddAccount("operator", AdministratorRoles.Administrator);
        var screen = CreateScreen(api, locale: "it");

        await screen.LoadAsync();

        Assert.Equal(["Lettore", "Amministratore"], screen.Accounts.Select(account => account.RoleTitle));
    }

    [Fact]
    public async Task AdministratorsCanCreateAccounts()
    {
        var screen = CreateScreen(TwoAccounts());

        await screen.LoadAsync();

        Assert.True(screen.NewAccountCommand.CanExecute(null));
    }

    [Fact]
    public async Task ReadersSeeNoChangeCommands()
    {
        var api = TwoAccounts();
        api.IsAdministrator = false;
        var screen = CreateScreen(api);
        await screen.LoadAsync();

        screen.SelectedAccount = screen.Accounts[0];

        Assert.Equal(
            new { CanWrite = false, CanCreate = false, CanChangeRole = false },
            new
            {
                screen.CanWrite,
                CanCreate = screen.NewAccountCommand.CanExecute(null),
                CanChangeRole = screen.ChangeRoleCommand.CanExecute(null)
            });
    }

    [Fact]
    public async Task CreatingAnAccountSendsTheUserNamePasswordAndRole()
    {
        var api = TwoAccounts();
        var dialogs = new FakeAdministratorAccountDialogs { OnEditor = editor => FillAndSaveAsync(editor, "editor-one", 1) };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewAccountCommand.ExecuteAsync();

        Assert.Equal(
            """{"userName":"editor-one","password":"new-account-password-1","role":"administrator"}""",
            api.Submissions.Single().Body);
    }

    [Fact]
    public async Task CreatingAnAccountListsItAndReportsSuccess()
    {
        var api = TwoAccounts();
        var dialogs = new FakeAdministratorAccountDialogs { OnEditor = editor => FillAndSaveAsync(editor, "editor-one", 0) };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewAccountCommand.ExecuteAsync();

        Assert.Equal(
            new { Status = (string?)"Action completed.", Listed = true },
            new { Status = screen.StatusMessage, Listed = screen.Accounts.Any(account => account.UserName == "editor-one") });
    }

    [Fact]
    public async Task ASavedAccountLeavesNoPasswordInTheDialog()
    {
        var dialogs = new FakeAdministratorAccountDialogs { OnEditor = editor => FillAndSaveAsync(editor, "editor-one", 0) };
        var screen = await LoadedScreenAsync(TwoAccounts(), dialogs);

        await screen.NewAccountCommand.ExecuteAsync();

        Assert.Equal((string.Empty, string.Empty), (dialogs.LastEditor!.Password, dialogs.LastEditor.ConfirmPassword));
    }

    [Fact]
    public async Task NewAccountsAreReadersByDefault()
    {
        var dialogs = new FakeAdministratorAccountDialogs();
        var screen = await LoadedScreenAsync(TwoAccounts(), dialogs);

        await screen.NewAccountCommand.ExecuteAsync();

        Assert.Equal(AdministratorRoles.Reader, dialogs.LastEditor!.SelectedRole.Role);
    }

    [Fact]
    public async Task DifferentPasswordsAreNotSent()
    {
        var api = TwoAccounts();
        var dialogs = new FakeAdministratorAccountDialogs
        {
            OnEditor = async editor =>
            {
                editor.Name = "editor-one";
                editor.Password = NewPassword;
                editor.ConfirmPassword = "another-password-1";
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewAccountCommand.ExecuteAsync();

        Assert.Equal(
            new { Submitted = false, Error = (string?)"The passwords do not match. Enter them again.", Password = string.Empty },
            new { Submitted = api.Submissions.Count > 0, Error = dialogs.LastEditor!.ErrorMessage, dialogs.LastEditor.Password });
    }

    [Fact]
    public async Task ALostRaceKeepsTheUserNameAndRoleButClearsThePassword()
    {
        var api = TwoAccounts();
        api.SubmitFailures["create-administrator"] = new ManagementApiException("errors.concurrentChange", HttpStatusCode.Conflict);
        var dialogs = new FakeAdministratorAccountDialogs { OnEditor = editor => FillAndSaveAsync(editor, "editor-one", 1) };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewAccountCommand.ExecuteAsync();

        var editor = dialogs.LastEditor!;
        Assert.Equal(
            new
            {
                Saved = false,
                UserName = "editor-one",
                Role = AdministratorRoles.Administrator,
                Password = string.Empty,
                ConfirmPassword = string.Empty,
                Error = (string?)"Someone saved a related change at the same time. Your input is kept: save again. The password was cleared for safety: enter it again."
            },
            new
            {
                Saved = editor.IsSaved,
                UserName = editor.Name,
                editor.SelectedRole.Role,
                editor.Password,
                editor.ConfirmPassword,
                Error = editor.ErrorMessage
            });
    }

    [Fact]
    public async Task SavingAgainAfterALostRaceCreatesTheAccount()
    {
        var api = TwoAccounts();
        api.SubmitFailures["create-administrator"] = new ManagementApiException("errors.concurrentChange", HttpStatusCode.Conflict);
        var dialogs = new FakeAdministratorAccountDialogs
        {
            OnEditor = async editor =>
            {
                await FillAndSaveAsync(editor, "editor-one", 0);
                editor.Password = NewPassword;
                editor.ConfirmPassword = NewPassword;
                await editor.SaveCommand.ExecuteAsync();
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewAccountCommand.ExecuteAsync();

        Assert.Contains(screen.Accounts, account => account.UserName == "editor-one");
    }

    [Theory]
    [InlineData("errors.invalidUserName", HttpStatusCode.BadRequest, "Enter a user name of 3 to 64 characters. Start with a letter or digit, and use only letters, digits, spaces, . _ @ + and -.")]
    [InlineData("errors.invalidPassword", HttpStatusCode.BadRequest, "Enter a password of 12 to 128 characters that is not only spaces.")]
    [InlineData("errors.invalidRole", HttpStatusCode.BadRequest, "Choose a role: Reader or Administrator.")]
    [InlineData("errors.nameAlreadyUsed", HttpStatusCode.Conflict, "This name is already used.")]
    [InlineData("errors.serviceUnavailable", HttpStatusCode.ServiceUnavailable, "The service is temporarily unavailable.")]
    [InlineData("errors.internalServerError", HttpStatusCode.InternalServerError, "An unexpected server error occurred.")]
    public async Task ACreationErrorIsShownInTheDialog(string code, HttpStatusCode status, string message)
    {
        var api = TwoAccounts();
        api.SubmitFailures["create-administrator"] = new ManagementApiException(code, status);
        var dialogs = new FakeAdministratorAccountDialogs { OnEditor = editor => FillAndSaveAsync(editor, "editor-one", 0) };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewAccountCommand.ExecuteAsync();

        Assert.Equal($"{message} The password was cleared for safety: enter it again.", dialogs.LastEditor!.ErrorMessage);
    }

    [Fact]
    public async Task ItalianCreationErrorsAreItalian()
    {
        var api = TwoAccounts();
        api.SubmitFailures["create-administrator"] = new ManagementApiException("errors.nameAlreadyUsed", HttpStatusCode.Conflict);
        var dialogs = new FakeAdministratorAccountDialogs { OnEditor = editor => FillAndSaveAsync(editor, "editor-one", 0) };
        var screen = CreateScreen(api, dialogs, "it");
        await screen.LoadAsync();

        await screen.NewAccountCommand.ExecuteAsync();

        Assert.Equal(
            $"{Italian("errors.nameAlreadyUsed")} Per sicurezza la password è stata cancellata: inseriscila di nuovo.",
            dialogs.LastEditor!.ErrorMessage);
    }

    [Fact]
    public async Task LosingTheAdministratorRoleWhileCreatingSaysSo()
    {
        var api = TwoAccounts();
        api.SubmitFailures["create-administrator"] = new ManagementApiException("errors.forbidden", HttpStatusCode.Forbidden);
        var dialogs = new FakeAdministratorAccountDialogs { OnEditor = editor => FillAndSaveAsync(editor, "editor-one", 0) };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewAccountCommand.ExecuteAsync();

        Assert.Equal("You are no longer an administrator, so you cannot change accounts.", dialogs.LastEditor!.ErrorMessage);
    }

    [Fact]
    public async Task LosingTheAdministratorRoleWhileCreatingClosesTheDialog()
    {
        var api = TwoAccounts();
        api.SubmitFailures["create-administrator"] = new ManagementApiException("errors.forbidden", HttpStatusCode.Forbidden);
        var closed = false;
        var dialogs = new FakeAdministratorAccountDialogs
        {
            OnEditor = editor =>
            {
                editor.CloseRequested += (_, _) => closed = true;
                return FillAndSaveAsync(editor, "editor-one", 0);
            }
        };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewAccountCommand.ExecuteAsync();

        Assert.True(closed);
    }

    [Fact]
    public async Task LosingTheAdministratorRoleWhileCreatingReloadsIntoTheReaderView()
    {
        var api = TwoAccounts();
        api.SubmitFailures["create-administrator"] = new ManagementApiException("errors.forbidden", HttpStatusCode.Forbidden);
        api.OnSubmitFailure = () => api.IsAdministrator = false;
        var dialogs = new FakeAdministratorAccountDialogs { OnEditor = editor => FillAndSaveAsync(editor, "editor-one", 0) };
        var screen = await LoadedScreenAsync(api, dialogs);

        await screen.NewAccountCommand.ExecuteAsync();

        Assert.Equal(
            new { screen.CanWrite, Status = screen.StatusMessage },
            new { CanWrite = false, Status = (string?)"You are no longer an administrator, so you cannot change accounts." });
    }

    [Fact]
    public async Task MakingAReaderAnAdministratorAsksForConfirmation()
    {
        var dialogs = new FakeAdministratorAccountDialogs();
        var screen = await LoadedScreenAsync(TwoAccounts(), dialogs);
        screen.SelectedAccount = screen.Accounts.Single(account => account.UserName == "auditor");

        await screen.ChangeRoleCommand.ExecuteAsync();

        Assert.Equal(
            "Give “auditor” the Administrator role? They will be able to change all data and every account.",
            dialogs.Confirmations.Single().Message);
    }

    [Fact]
    public async Task ConfirmingSendsTheOtherRole()
    {
        var api = TwoAccounts();
        var screen = await LoadedScreenAsync(api);
        screen.SelectedAccount = screen.Accounts.Single(account => account.UserName == "auditor");

        await screen.ChangeRoleCommand.ExecuteAsync();

        Assert.Equal(
            new { Role = AdministratorRoles.Administrator, Listed = "Administrator", Status = (string?)"Action completed." },
            new
            {
                api.Accounts.Single(account => account.UserName == "auditor").Role,
                Listed = screen.Accounts.Single(account => account.UserName == "auditor").RoleTitle,
                Status = screen.StatusMessage
            });
    }

    [Fact]
    public async Task CancellingTheConfirmationChangesNothing()
    {
        var api = TwoAccounts();
        var screen = await LoadedScreenAsync(api, new FakeAdministratorAccountDialogs { ConfirmResult = false });
        screen.SelectedAccount = screen.Accounts.Single(account => account.UserName == "auditor");

        await screen.ChangeRoleCommand.ExecuteAsync();

        Assert.Empty(api.Submissions);
    }

    [Fact]
    public async Task MakingAnAdministratorAReaderNamesTheReaderRole()
    {
        var api = TwoAccounts();
        api.AddAccount("second-admin", AdministratorRoles.Administrator);
        var dialogs = new FakeAdministratorAccountDialogs();
        var screen = await LoadedScreenAsync(api, dialogs);
        screen.SelectedAccount = screen.Accounts.Single(account => account.UserName == "operator");

        await screen.ChangeRoleCommand.ExecuteAsync();

        Assert.Equal(
            ("Give “operator” the Reader role? They will only be able to view data.", "Make reader"),
            (dialogs.Confirmations.Single().Message, dialogs.Confirmations.Single().ConfirmLabel));
    }

    [Theory]
    [InlineData("auditor", "Make administrator")]
    [InlineData("operator", "Make reader")]
    public async Task TheRoleButtonOffersTheOtherRole(string userName, string label)
    {
        var screen = await LoadedScreenAsync(TwoAccounts());

        screen.SelectedAccount = screen.Accounts.Single(account => account.UserName == userName);

        Assert.Equal(label, screen.ChangeRoleLabel);
    }

    [Fact]
    public async Task TheOnlyAdministratorCannotBecomeAReader()
    {
        var screen = await LoadedScreenAsync(TwoAccounts());

        screen.SelectedAccount = screen.Accounts.Single(account => account.UserName == "operator");

        Assert.False(screen.ChangeRoleCommand.CanExecute(null));
    }

    [Fact]
    public async Task TheScreenExplainsWhyTheOnlyAdministratorCannotBecomeAReader()
    {
        var screen = await LoadedScreenAsync(TwoAccounts());

        screen.SelectedAccount = screen.Accounts.Single(account => account.UserName == "operator");

        Assert.Equal(
            "“operator” is the only administrator. There must always be at least one, so this account cannot become a reader.",
            screen.LastAdministratorNote);
    }

    [Fact]
    public async Task AnAdministratorWithAnotherAdministratorCanBecomeAReader()
    {
        var api = TwoAccounts();
        api.AddAccount("second-admin", AdministratorRoles.Administrator);
        var screen = await LoadedScreenAsync(api);

        screen.SelectedAccount = screen.Accounts.Single(account => account.UserName == "operator");

        Assert.Equal((true, (string?)null), (screen.ChangeRoleCommand.CanExecute(null), screen.LastAdministratorNote));
    }

    [Fact]
    public async Task TheServerRefusingTheLastAdministratorIsExplained()
    {
        var screen = await ScreenWithAStaleSecondAdministratorAsync();

        await screen.ChangeRoleCommand.ExecuteAsync();

        Assert.Equal(
            "This is the only administrator. There must always be at least one, so it cannot become a reader.",
            screen.StatusMessage);
    }

    [Fact]
    public async Task TheServerRefusingTheLastAdministratorReloadsTheList()
    {
        var screen = await ScreenWithAStaleSecondAdministratorAsync();

        await screen.ChangeRoleCommand.ExecuteAsync();

        Assert.Equal(
            new { CanChangeRole = false, HasLastAdministratorNote = true },
            new { CanChangeRole = screen.ChangeRoleCommand.CanExecute(null), screen.HasLastAdministratorNote });
    }

    private static async Task<AdministratorAccountScreenViewModel> ScreenWithAStaleSecondAdministratorAsync()
    {
        var api = TwoAccounts();
        var secondAdministrator = api.AddAccount("second-admin", AdministratorRoles.Administrator);
        var screen = await LoadedScreenAsync(api);
        screen.SelectedAccount = screen.Accounts.Single(account => account.UserName == "operator");
        secondAdministrator.Role = AdministratorRoles.Reader;
        return screen;
    }

    [Fact]
    public async Task ALostRoleChangeRaceOffersToSaveAgain()
    {
        var api = TwoAccounts();
        api.SubmitFailures["change-administrator-role"] = new ManagementApiException("errors.concurrentChange", HttpStatusCode.Conflict);
        var screen = await LoadedScreenAsync(api);
        screen.SelectedAccount = screen.Accounts.Single(account => account.UserName == "auditor");

        await screen.ChangeRoleCommand.ExecuteAsync();

        Assert.Equal(
            new
            {
                Status = (string?)"Someone saved a related change at the same time. Your input is kept: save again.",
                Selected = (string?)"auditor",
                CanSaveAgain = true
            },
            new
            {
                Status = screen.StatusMessage,
                Selected = screen.SelectedAccount?.UserName,
                CanSaveAgain = screen.ChangeRoleCommand.CanExecute(null)
            });
    }

    [Fact]
    public async Task LosingTheAdministratorRoleWhileChangingARoleReloadsIntoTheReaderView()
    {
        var api = TwoAccounts();
        api.SubmitFailures["change-administrator-role"] = new ManagementApiException("errors.forbidden", HttpStatusCode.Forbidden);
        api.OnSubmitFailure = () => api.IsAdministrator = false;
        var screen = await LoadedScreenAsync(api);
        screen.SelectedAccount = screen.Accounts.Single(account => account.UserName == "auditor");

        await screen.ChangeRoleCommand.ExecuteAsync();

        Assert.Equal(
            new { CanWrite = false, Status = (string?)"You are no longer an administrator, so you cannot change accounts." },
            new { screen.CanWrite, Status = screen.StatusMessage });
    }

    [Fact]
    public async Task ADemotionBeforeTheClickReloadsIntoTheReaderView()
    {
        var api = TwoAccounts();
        var screen = await LoadedScreenAsync(api);
        screen.SelectedAccount = screen.Accounts.Single(account => account.UserName == "auditor");
        api.IsAdministrator = false;

        await screen.ChangeRoleCommand.ExecuteAsync();

        Assert.Equal(
            new { CanWrite = false, Status = (string?)"You are no longer an administrator, so you cannot change accounts." },
            new { screen.CanWrite, Status = screen.StatusMessage });
    }

    [Fact]
    public async Task DemotingYourselfReloadsIntoTheReaderView()
    {
        var api = TwoAccounts();
        api.AddAccount("second-admin", AdministratorRoles.Administrator);
        api.SignedInAccount = api.Accounts.Single(account => account.UserName == "operator");
        var screen = await LoadedScreenAsync(api);
        screen.SelectedAccount = screen.Accounts.Single(account => account.UserName == "operator");

        await screen.ChangeRoleCommand.ExecuteAsync();

        Assert.Equal(
            new { CanWrite = false, Role = "Reader" },
            new { screen.CanWrite, Role = screen.Accounts.Single(account => account.UserName == "operator").RoleTitle });
    }

    private static async Task FillAndSaveAsync(AdministratorAccountEditorViewModel editor, string userName, int roleIndex)
    {
        editor.Name = userName;
        editor.Password = NewPassword;
        editor.ConfirmPassword = NewPassword;
        editor.SelectedRole = editor.Roles[roleIndex];
        await editor.SaveCommand.ExecuteAsync();
    }

    private static FakeAdministratorAccountApi TwoAccounts()
    {
        var api = new FakeAdministratorAccountApi();
        api.AddAccount("operator", AdministratorRoles.Administrator);
        api.AddAccount("auditor", AdministratorRoles.Reader);
        return api;
    }

    private static string Italian(string key) => new JsonLocalizer().Translate(key, "it");

    private static async Task<AdministratorAccountScreenViewModel> LoadedScreenAsync(
        FakeAdministratorAccountApi api,
        FakeAdministratorAccountDialogs? dialogs = null)
    {
        var screen = CreateScreen(api, dialogs);
        await screen.LoadAsync();
        return screen;
    }

    private static AdministratorAccountScreenViewModel CreateScreen(
        FakeAdministratorAccountApi api,
        FakeAdministratorAccountDialogs? dialogs = null,
        string locale = "en") =>
        new(api, new JsonLocalizer(), dialogs ?? new FakeAdministratorAccountDialogs(), "http://localhost:5000/api", locale,
            FakeAdministratorAccountApi.AccountsHref);
}
