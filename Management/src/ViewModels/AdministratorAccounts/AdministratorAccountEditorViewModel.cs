using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.AdministratorAccounts;

/// <summary>
/// The dialog that creates an administrator account. <see cref="CatalogEditorViewModel.Name"/> holds the user name.
/// The password fields are cleared after every request, whether it succeeds or fails, so the client never keeps a
/// password; after a failure the user name and role stay and the user enters the password again.
/// </summary>
public sealed class AdministratorAccountEditorViewModel : CatalogEditorViewModel
{
    private readonly Func<AdministratorAccountEditorViewModel, Task<bool>> _submit;
    private string _password = string.Empty;
    private string _confirmPassword = string.Empty;
    private AdministratorRoleChoice _selectedRole;

    public AdministratorAccountEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        Func<AdministratorAccountEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, "accounts.newAccountTitle")
    {
        _submit = submit;
        Roles =
        [
            new AdministratorRoleChoice(AdministratorRoles.Reader, Translate("accounts.role.reader")),
            new AdministratorRoleChoice(AdministratorRoles.Administrator, Translate("accounts.role.administrator"))
        ];
        _selectedRole = Roles[0];
    }

    public IReadOnlyList<AdministratorRoleChoice> Roles { get; }

    public string UserNameLabel => Translate("accounts.userName");

    public string PasswordLabel => Translate("accounts.password");

    public string ConfirmPasswordLabel => Translate("accounts.confirmPassword");

    public string RoleLabel => Translate("accounts.role");

    public string CredentialRules => Translate("accounts.credentialRules");

    public string Password
    {
        get => _password;
        set
        {
            if (_password == value)
            {
                return;
            }

            _password = value;
            OnPropertyChanged();
        }
    }

    public string ConfirmPassword
    {
        get => _confirmPassword;
        set
        {
            if (_confirmPassword == value)
            {
                return;
            }

            _confirmPassword = value;
            OnPropertyChanged();
        }
    }

    public AdministratorRoleChoice SelectedRole
    {
        get => _selectedRole;
        set
        {
            if (_selectedRole == value || value is null)
            {
                return;
            }

            _selectedRole = value;
            OnPropertyChanged();
        }
    }

    internal JsonElement CreateRequestBody() =>
        JsonSerializer.SerializeToElement(new { userName = Name, password = Password, role = SelectedRole.Role });

    private protected override async Task<bool> SubmitAsync()
    {
        if (Password != ConfirmPassword)
        {
            ClearPasswords();
            ErrorMessage = Translate("accounts.passwordsDoNotMatch");
            return false;
        }

        bool saved;
        try
        {
            saved = await _submit(this);
        }
        finally
        {
            ClearPasswords();
        }

        if (!saved)
        {
            ErrorMessage = $"{ErrorMessage} {Translate("accounts.enterPasswordAgain")}".TrimStart();
        }

        return saved;
    }

    private void ClearPasswords()
    {
        Password = string.Empty;
        ConfirmPassword = string.Empty;
    }
}
