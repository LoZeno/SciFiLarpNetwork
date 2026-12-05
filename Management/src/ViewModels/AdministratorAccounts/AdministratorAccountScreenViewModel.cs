using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;
using SciFiLarpNetwork.Management.Api.AdministratorAccounts;
using SciFiLarpNetwork.Management.Api.Skills;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.AdministratorAccounts;

/// <summary>
/// The administrator accounts screen: lists every account with its role and creation time. Administrators can
/// create accounts and switch an account's role after a confirmation; the only administrator cannot become a reader.
/// Readers get no change commands, and the server still authorizes every change.
/// </summary>
public sealed class AdministratorAccountScreenViewModel : ScreenViewModel
{
    private const string CreateActionName = "create-administrator";
    private const string ChangeRoleActionName = "change-administrator-role";

    /// <summary>
    /// The client disables Make reader for the only administrator it knows of, so this refusal means the list is
    /// stale: another administrator was demoted since it loaded.
    /// </summary>
    private const string LastAdministratorCode = "errors.lastAdministrator";
    private readonly IAdministratorAccountDialogService _dialogs;
    private readonly string _accountsHref;
    private readonly AsyncCommand _reloadCommand;
    private SirenEntity? _directory;
    private AdministratorAccountListItem? _selectedAccount;
    private int _loadGeneration;

    public AdministratorAccountScreenViewModel(
        IManagementApiClient apiClient,
        IManagementLocalizer localizer,
        IAdministratorAccountDialogService dialogs,
        string apiBaseUrl,
        string locale,
        string accountsHref)
        : base(apiClient, localizer, apiBaseUrl, locale)
    {
        _dialogs = dialogs;
        _accountsHref = accountsHref;
        _reloadCommand = new AsyncCommand(LoadAsync, HandleUnexpectedFailure);
        NewAccountCommand = new AsyncCommand(() => RunAsync(CreateAccountAsync), HandleUnexpectedFailure, () => CanWrite && !IsBusy);
        ChangeRoleCommand = new AsyncCommand(
            () => RunAsync(ChangeRoleAsync),
            HandleUnexpectedFailure,
            () => CanWrite && !IsBusy && SelectedAccount is not null && !IsOnlyAdministrator(SelectedAccount));
    }

    public AsyncCommand NewAccountCommand { get; }

    public AsyncCommand ChangeRoleCommand { get; }

    public ObservableCollection<AdministratorAccountListItem> Accounts { get; } = [];

    public AdministratorAccountListItem? SelectedAccount
    {
        get => _selectedAccount;
        set
        {
            if (_selectedAccount == value)
            {
                return;
            }

            _selectedAccount = value;
            OnPropertyChanged();
            OnRoleStateChanged();
        }
    }

    public string AccountsHeading => Translate("accounts.accounts");

    public string UserNameHeader => Translate("accounts.userName");

    public string RoleHeader => Translate("accounts.role");

    public string CreatedAtHeader => Translate("accounts.createdAt");

    public string NewAccountLabel => Translate("accounts.newAccount");

    public string ChangeRoleLabel =>
        Translate(SelectedAccount is { IsAdministrator: true } ? "accounts.makeReader" : "accounts.makeAdministrator");

    /// <summary>Explains why the only administrator cannot become a reader.</summary>
    public string? LastAdministratorNote =>
        CanWrite && SelectedAccount is { } account && IsOnlyAdministrator(account)
            ? string.Format(CultureInfo.CurrentCulture, Translate("accounts.lastAdministratorNote"), account.UserName)
            : null;

    public bool HasLastAdministratorNote => LastAdministratorNote is not null;

    public override Task LoadAsync() => RunAsync(LoadAccountsCoreAsync);

    private protected override void OnLocaleChanged()
    {
        OnPropertyChanged(nameof(AccountsHeading));
        OnPropertyChanged(nameof(UserNameHeader));
        OnPropertyChanged(nameof(RoleHeader));
        OnPropertyChanged(nameof(CreatedAtHeader));
        OnPropertyChanged(nameof(NewAccountLabel));
        OnRoleStateChanged();
        _reloadCommand.Execute(null);
    }

    private protected override void NotifyCommandsChanged()
    {
        NewAccountCommand.NotifyCanExecuteChanged();
        ChangeRoleCommand.NotifyCanExecuteChanged();
        OnPropertyChanged(nameof(LastAdministratorNote));
        OnPropertyChanged(nameof(HasLastAdministratorNote));
    }

    private void OnRoleStateChanged()
    {
        OnPropertyChanged(nameof(ChangeRoleLabel));
        NotifyCommandsChanged();
    }

    private async Task LoadAccountsCoreAsync()
    {
        var generation = ++_loadGeneration;
        var directory = await GetAsync(_accountsHref);
        if (generation != _loadGeneration)
        {
            return;
        }

        _directory = directory;
        IsLoaded = true;
        CanWrite = directory.FindAction(CreateActionName) is not null;
        var selectedId = SelectedAccount?.AccountId;
        ReplaceAll(Accounts, (directory.Entities ?? []).Select(ToListItem));
        SelectedAccount = Accounts.FirstOrDefault(account => account.AccountId == selectedId);
        OnRoleStateChanged();
    }

    private async Task CreateAccountAsync()
    {
        var createAction = _directory?.FindAction(CreateActionName) ?? throw MissingAction();
        var lostAuthority = false;
        var editor = new AdministratorAccountEditorViewModel(
            Localizer,
            Locale,
            async editor =>
            {
                try
                {
                    await SubmitAsync(createAction, editor.CreateRequestBody());
                    return AdministratorAccountSubmitOutcome.Saved;
                }
                catch (ManagementApiException failure) when (failure.StatusCode == HttpStatusCode.Forbidden)
                {
                    lostAuthority = true;
                    editor.ErrorMessage = Translate("accounts.noLongerAdministrator");
                    return AdministratorAccountSubmitOutcome.LostAuthority;
                }
                catch (Exception failure) when (IsExpectedFailure(failure))
                {
                    editor.ErrorMessage = Report(failure);
                    return AdministratorAccountSubmitOutcome.Failed;
                }
            });
        await _dialogs.ShowEditorAsync(editor);
        if (editor.IsSaved || lostAuthority)
        {
            await LoadAccountsCoreAsync();
            StatusMessage = Translate(editor.IsSaved ? "actions.completed" : "accounts.noLongerAdministrator");
        }
    }

    private async Task ChangeRoleAsync()
    {
        var account = SelectedAccount ?? throw MissingAction();
        var resource = await GetAsync(account.Href);
        if (resource.FindAction(ChangeRoleActionName) is not { } action)
        {
            await ReloadAfterLostAuthorityAsync();
            return;
        }

        var makeReader = account.IsAdministrator;
        var confirmed = await _dialogs.ConfirmAsync(new ConfirmationRequest(
            Translate("skills.confirmTitle"),
            string.Format(
                CultureInfo.CurrentCulture,
                Translate(makeReader ? "accounts.confirmMakeReader" : "accounts.confirmMakeAdministrator"),
                account.UserName),
            Translate(makeReader ? "accounts.makeReader" : "accounts.makeAdministrator"),
            Translate("common.cancel")));
        if (!confirmed)
        {
            return;
        }

        var role = makeReader ? AdministratorRoles.Reader : AdministratorRoles.Administrator;
        try
        {
            await SubmitAsync(action, JsonSerializer.SerializeToElement(new { role }));
        }
        catch (ManagementApiException failure) when (failure.StatusCode == HttpStatusCode.Forbidden)
        {
            await ReloadAfterLostAuthorityAsync();
            return;
        }
        catch (ManagementApiException failure) when (failure.ErrorCode == LastAdministratorCode)
        {
            await LoadAccountsCoreAsync();
            StatusMessage = Report(failure);
            return;
        }

        await LoadAccountsCoreAsync();
        StatusMessage = Translate("actions.completed");
    }

    /// <summary>
    /// The server reads the role again on every request, so a missing action or a 403 means the signed-in account was
    /// demoted while the screen was open; reloading removes the change commands.
    /// </summary>
    private async Task ReloadAfterLostAuthorityAsync()
    {
        await LoadAccountsCoreAsync();
        StatusMessage = Translate("accounts.noLongerAdministrator");
    }

    private bool IsOnlyAdministrator(AdministratorAccountListItem account) =>
        account.IsAdministrator && Accounts.Count(item => item.IsAdministrator) == 1;

    private AdministratorAccountListItem ToListItem(SirenSubEntity entity)
    {
        var account = SirenProperties.Read<AdministratorAccountProperties>(entity.Properties);
        return new AdministratorAccountListItem(
            account.AccountId,
            account.UserName,
            account.Role,
            Translate(account.Role == AdministratorRoles.Administrator ? "accounts.role.administrator" : "accounts.role.reader"),
            account.CreatedAtUtc.ToLocalTime().ToString("g", CultureInfo.CurrentCulture),
            entity.Href ?? throw MissingAction());
    }
}
