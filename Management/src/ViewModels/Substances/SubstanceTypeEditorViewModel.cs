using System.Text.Json;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Substances;

/// <summary>
/// The dialog that names a new substance type and chooses its role, or renames one. The role is chosen only for a new
/// type, because it never changes afterwards.
/// </summary>
public sealed class SubstanceTypeEditorViewModel : CatalogEditorViewModel
{
    private readonly Func<SubstanceTypeEditorViewModel, Task<bool>> _submit;
    private SubstanceOption? _selectedRole;

    internal SubstanceTypeEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        string titleKey,
        IReadOnlyList<SubstanceOption> roles,
        Func<SubstanceTypeEditorViewModel, Task<bool>> submit)
        : base(localizer, locale, titleKey)
    {
        Roles = roles;
        _submit = submit;
    }

    /// <summary>The roles to choose from; empty for a rename.</summary>
    public IReadOnlyList<SubstanceOption> Roles { get; }

    public bool ChoosesRole => Roles.Count > 0;

    public string NameHelp => Translate("substances.typeNameHelp");

    public string RoleLabel => Translate("substances.role");

    public string RoleHelp => Translate("substances.roleHelp");

    public SubstanceOption? SelectedRole
    {
        get => _selectedRole;
        set
        {
            if (_selectedRole == value)
            {
                return;
            }

            _selectedRole = value;
            OnPropertyChanged();
        }
    }

    internal JsonElement CreateBody(long? version) =>
        version is { } current
            ? JsonSerializer.SerializeToElement(new { version = current, name = Name })
            : JsonSerializer.SerializeToElement(new { name = Name, role = SelectedRole?.Value });

    private protected override Task<bool> SubmitAsync()
    {
        if (ChoosesRole && SelectedRole is null)
        {
            ErrorMessage = Localizer.TranslateApiError("errors.invalidSubstanceRole", Locale);
            return Task.FromResult(false);
        }

        return _submit(this);
    }
}
