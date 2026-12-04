using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.ViewModels.EventPrints;

/// <summary>
/// The dialog that puts a subject on an event's print list with a number of copies. To add, the user picks a kind, an
/// optional type and a search text, then one subject; a subject already on the list shows its count, which saving
/// replaces. To change copies, the subject is fixed. The dialog stays open when saving fails, showing the error, and
/// closes when it succeeds.
/// </summary>
public sealed class EventPrintEntryEditorViewModel : ObservableViewModel
{
    public const int MinimumCopies = 1;
    public const int MaximumCopies = 50;

    private readonly IManagementLocalizer _localizer;
    private readonly string _locale;
    private readonly IReadOnlyDictionary<(string Kind, Guid SubjectId), int> _currentCopies;
    private readonly Func<EventPrintEntryEditorViewModel, string, Task<IReadOnlyList<EventPrintChoice>>> _loadTypes;
    private readonly Func<EventPrintEntryEditorViewModel, string, Guid?, string, Task<IReadOnlyList<EventPrintSubjectChoice>>> _search;
    private readonly Func<EventPrintEntryEditorViewModel, Task<bool>> _submit;
    private readonly AsyncCommand _loadTypesCommand;
    private EventPrintChoice? _selectedKind;
    private EventPrintChoice? _selectedType;
    private EventPrintSubjectChoice? _selectedSubject;
    private string _searchText = string.Empty;
    private decimal? _copies = MinimumCopies;
    private string? _errorMessage;
    private bool _isWorking;

    // Clearing the subject list makes its control clear the selection; that must not count as the user choosing again.
    private bool _isReplacingSubjects;
    private int _typeGeneration;
    private int _searchGeneration;

    /// <param name="kinds">The kinds to choose from; empty when <paramref name="fixedSubject"/> is set.</param>
    /// <param name="fixedSubject">The subject whose copies change, or <see langword="null"/> to add a subject.</param>
    /// <param name="currentCopies">The copies of the subjects already on the list.</param>
    /// <param name="loadTypes">Loads a kind's types, “all types” first; reports failures in the dialog.</param>
    /// <param name="search">Finds the subjects of a kind, type and text that are not archived; reports failures in the dialog.</param>
    /// <param name="submit">Saves the chosen subject and copies; reports whether the dialog can close.</param>
    internal EventPrintEntryEditorViewModel(
        IManagementLocalizer localizer,
        string locale,
        IReadOnlyList<EventPrintChoice> kinds,
        EventPrintSubjectChoice? fixedSubject,
        IReadOnlyDictionary<(string Kind, Guid SubjectId), int> currentCopies,
        Func<EventPrintEntryEditorViewModel, string, Task<IReadOnlyList<EventPrintChoice>>> loadTypes,
        Func<EventPrintEntryEditorViewModel, string, Guid?, string, Task<IReadOnlyList<EventPrintSubjectChoice>>> search,
        Func<EventPrintEntryEditorViewModel, Task<bool>> submit)
    {
        _localizer = localizer;
        _locale = locale;
        _currentCopies = currentCopies;
        _loadTypes = loadTypes;
        _search = search;
        _submit = submit;
        Kinds = kinds;
        IsSubjectFixed = fixedSubject is not null;
        Title = Translate(IsSubjectFixed ? "eventPrints.changeCopiesTitle" : "eventPrints.addTitle");
        SearchCommand = new AsyncCommand(SearchAsync, HandleUnexpectedFailure, () => !_isWorking && !IsSubjectFixed && SelectedKind is not null);
        SaveCommand = new AsyncCommand(SaveAsync, HandleUnexpectedFailure, () => !_isWorking && SelectedSubject is not null);
        CancelCommand = new DelegateCommand(() => CloseRequested?.Invoke(this, EventArgs.Empty), () => !_isWorking);
        _loadTypesCommand = new AsyncCommand(LoadTypesAsync, HandleUnexpectedFailure);
        if (fixedSubject is not null)
        {
            Subjects.Add(fixedSubject);
            SelectedSubject = fixedSubject;
        }
    }

    public event EventHandler? CloseRequested;

    public AsyncCommand SearchCommand { get; }

    public AsyncCommand SaveCommand { get; }

    public DelegateCommand CancelCommand { get; }

    public IReadOnlyList<EventPrintChoice> Kinds { get; }

    public ObservableCollection<EventPrintChoice> Types { get; } = [];

    public ObservableCollection<EventPrintSubjectChoice> Subjects { get; } = [];

    public bool IsSubjectFixed { get; }

    public bool CanChooseSubject => !IsSubjectFixed;

    public bool IsSaved { get; private set; }

    public string Title { get; }

    public string KindLabel => Translate("eventPrints.kind");

    public string TypeLabel => Translate("eventPrints.type");

    public string SearchLabel => Translate("eventPrints.search");

    public string SearchButtonLabel => Translate("eventPrints.searchButton");

    public string SubjectsLabel => Translate("eventPrints.subject");

    public string CopiesLabel => Translate("eventPrints.copies");

    public string SaveLabel => Translate("common.save");

    public string CancelLabel => Translate("common.cancel");

    public static decimal Minimum => MinimumCopies;

    public static decimal Maximum => MaximumCopies;

    /// <summary>The count of the selected subject when it is already on the list, which saving replaces.</summary>
    public string? CurrentCopiesText =>
        SelectedSubject is { } subject && _currentCopies.TryGetValue((subject.Kind, subject.SubjectId), out var copies)
            ? string.Format(CultureInfo.CurrentCulture, Translate("eventPrints.currentCopies"), copies)
            : null;

    public bool HasCurrentCopies => CurrentCopiesText is not null;

    public bool HasTypes => Types.Count > 1;

    public EventPrintChoice? SelectedKind
    {
        get => _selectedKind;
        set
        {
            if (_selectedKind == value)
            {
                return;
            }

            _selectedKind = value;
            OnPropertyChanged();
            Subjects.Clear();
            SelectedSubject = null;
            SearchCommand.NotifyCanExecuteChanged();
            _loadTypesCommand.Execute(null);
        }
    }

    public EventPrintChoice? SelectedType
    {
        get => _selectedType;
        set
        {
            if (_selectedType == value)
            {
                return;
            }

            _selectedType = value;
            OnPropertyChanged();
        }
    }

    public string Search
    {
        get => _searchText;
        set
        {
            if (_searchText == value)
            {
                return;
            }

            _searchText = value;
            OnPropertyChanged();
        }
    }

    public EventPrintSubjectChoice? SelectedSubject
    {
        get => _selectedSubject;
        set
        {
            if (_selectedSubject == value || _isReplacingSubjects)
            {
                return;
            }

            _selectedSubject = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(CurrentCopiesText));
            OnPropertyChanged(nameof(HasCurrentCopies));
            if (value is not null && _currentCopies.TryGetValue((value.Kind, value.SubjectId), out var copies))
            {
                Copies = copies;
            }

            SaveCommand.NotifyCanExecuteChanged();
        }
    }

    public decimal? Copies
    {
        get => _copies;
        set
        {
            if (_copies == value)
            {
                return;
            }

            _copies = value;
            OnPropertyChanged();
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

    /// <summary>The whole number of copies, or <see langword="null"/> when the field holds no valid count.</summary>
    internal int? CopyCount =>
        Copies is { } copies && copies == decimal.Truncate(copies) && copies is >= MinimumCopies and <= MaximumCopies
            ? (int)copies
            : null;

    private string Translate(string key) => _localizer.Translate(key, _locale);

    /// <summary>Loads the selected kind's types; a later kind's types win over an earlier, slower answer.</summary>
    private async Task LoadTypesAsync()
    {
        var generation = ++_typeGeneration;
        Types.Clear();
        SelectedType = null;
        OnPropertyChanged(nameof(HasTypes));
        if (SelectedKind is not { } kind)
        {
            return;
        }

        var types = await _loadTypes(this, kind.Value);
        if (generation != _typeGeneration)
        {
            return;
        }

        foreach (var type in types)
        {
            Types.Add(type);
        }

        SelectedType = Types.FirstOrDefault();
        OnPropertyChanged(nameof(HasTypes));
    }

    private async Task SearchAsync()
    {
        var kind = SelectedKind ?? throw new InvalidOperationException("No kind is selected.");
        var generation = ++_searchGeneration;
        ErrorMessage = null;
        var found = await _search(this, kind.Value, SelectedType?.Id, Search);
        if (generation != _searchGeneration || kind != SelectedKind)
        {
            return;
        }

        var selectedId = SelectedSubject?.SubjectId;
        _isReplacingSubjects = true;
        try
        {
            Subjects.Clear();
            foreach (var subject in found)
            {
                Subjects.Add(subject);
            }
        }
        finally
        {
            _isReplacingSubjects = false;
        }

        // The new list holds a new record equal to the selected one, so the setter would return early and the list
        // would show no selection. Re-select it directly, without the setter loading the list's count over typed copies.
        if (Subjects.FirstOrDefault(subject => subject.SubjectId == selectedId) is { } kept)
        {
            _selectedSubject = kept;
            OnPropertyChanged(nameof(SelectedSubject));
            OnPropertyChanged(nameof(CurrentCopiesText));
            OnPropertyChanged(nameof(HasCurrentCopies));
            SaveCommand.NotifyCanExecuteChanged();
        }
        else
        {
            SelectedSubject = null;
        }

        if (Subjects.Count == 0)
        {
            ErrorMessage = Translate("eventPrints.noSubjectsFound");
        }
    }

    private async Task SaveAsync()
    {
        if (CopyCount is null)
        {
            ErrorMessage = Translate("errors.invalidPrintListCopyCount");
            return;
        }

        SetWorking(true);
        ErrorMessage = null;
        bool saved;
        try
        {
            saved = await _submit(this);
        }
        finally
        {
            SetWorking(false);
        }

        if (saved)
        {
            IsSaved = true;
            CloseRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    private void SetWorking(bool isWorking)
    {
        _isWorking = isWorking;
        SearchCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
        CancelCommand.NotifyCanExecuteChanged();
    }

    private void HandleUnexpectedFailure(Exception exception)
    {
        Trace.TraceError("Unhandled event print entry exception: {0}", exception);
        ErrorMessage = Translate("common.error");
    }
}
