using System.Diagnostics;
using System.Globalization;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.Conditions;

/// <summary>
/// The dialog that picks a condition to assign to a character and shows its description. The dialog stays open when
/// the user declines the confirmation or the assignment fails, showing the error, and closes when it succeeds.
/// </summary>
public sealed class ConditionAssignViewModel : ObservableViewModel
{
    private readonly IManagementLocalizer _localizer;
    private readonly string _locale;
    private readonly Func<ConditionAssignViewModel, ConditionListItem, Task<bool>> _assign;
    private ConditionListItem? _selectedCondition;
    private string? _errorMessage;
    private bool _isAssigning;

    /// <param name="conditions">The conditions that can be assigned.</param>
    /// <param name="assign">
    /// Confirms and assigns the chosen condition; reports whether the dialog can close. It sets
    /// <see cref="ErrorMessage"/> when the assignment fails.
    /// </param>
    internal ConditionAssignViewModel(
        IManagementLocalizer localizer,
        string locale,
        string characterName,
        IReadOnlyList<ConditionListItem> conditions,
        Func<ConditionAssignViewModel, ConditionListItem, Task<bool>> assign)
    {
        _localizer = localizer;
        _locale = locale;
        _assign = assign;
        Title = string.Format(CultureInfo.CurrentCulture, Translate("conditions.assignTitle"), characterName);
        Conditions = conditions;
        AssignCommand = new AsyncCommand(AssignAsync, HandleUnexpectedFailure, () => !_isAssigning && SelectedCondition is not null);
        CancelCommand = new DelegateCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty), () => !_isAssigning);
    }

    public event EventHandler? CloseRequested;

    public AsyncCommand AssignCommand { get; }

    public DelegateCommand CancelCommand { get; }

    public IReadOnlyList<ConditionListItem> Conditions { get; }

    public bool IsAssigned { get; private set; }

    public string Title { get; }

    public string ConditionsLabel => Translate("conditions.conditions");

    public string DescriptionLabel => Translate("conditions.description");

    public string AssignLabel => Translate("conditions.assign");

    public string CancelLabel => Translate("common.cancel");

    public string? Placeholder => Conditions.Count == 0 ? Translate("conditions.noneToAssign") : null;

    public bool HasPlaceholder => Placeholder is not null;

    public string SelectedDescription => SelectedCondition?.Description ?? string.Empty;

    public ConditionListItem? SelectedCondition
    {
        get => _selectedCondition;
        set
        {
            if (_selectedCondition == value)
            {
                return;
            }

            _selectedCondition = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(SelectedDescription));
            AssignCommand.NotifyCanExecuteChanged();
        }
    }

    public string? ErrorMessage
    {
        get => _errorMessage;
        set
        {
            if (_errorMessage == value)
            {
                return;
            }

            _errorMessage = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(HasError));
        }
    }

    public bool HasError => !string.IsNullOrEmpty(ErrorMessage);

    private string Translate(string key) => _localizer.Translate(key, _locale);

    private async Task AssignAsync()
    {
        var condition = SelectedCondition ?? throw new InvalidOperationException("No condition is selected.");
        SetAssigning(true);
        ErrorMessage = null;
        bool assigned;
        try
        {
            assigned = await _assign(this, condition);
        }
        finally
        {
            SetAssigning(false);
        }

        if (assigned)
        {
            IsAssigned = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void SetAssigning(bool isAssigning)
    {
        _isAssigning = isAssigning;
        AssignCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }

    private void HandleUnexpectedFailure(Exception exception)
    {
        Trace.TraceError("Unhandled condition assignment exception: {0}", exception);
        ErrorMessage = Translate("common.error");
    }
}
