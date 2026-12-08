using System.Collections.ObjectModel;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

/// <summary>One of the two lists of the species and character types screen, with its own selection and commands.</summary>
public sealed class CharacterCategoryListViewModel : ObservableViewModel
{
    private readonly ICharacterCategoryListHost _host;
    private readonly AsyncCommand _reloadCommand;
    private CharacterCategoryListItem? _selectedEntry;
    private bool _showArchived;

    internal CharacterCategoryListViewModel(CharacterCategoryKind kind, ICharacterCategoryListHost host)
    {
        Kind = kind;
        _host = host;
        _reloadCommand = new AsyncCommand(() => host.ReloadAsync(this), host.HandleUnexpectedFailure);
        NewCommand = new AsyncCommand(() => host.CreateAsync(this), host.HandleUnexpectedFailure, () => host.CanChange);
        EditCommand = new AsyncCommand(() => host.EditAsync(this), host.HandleUnexpectedFailure, CanChangeSelected);
        ToggleArchiveCommand = new AsyncCommand(() => host.ToggleArchiveAsync(this), host.HandleUnexpectedFailure, CanChangeSelected);
    }

    public AsyncCommand NewCommand { get; }

    public AsyncCommand EditCommand { get; }

    public AsyncCommand ToggleArchiveCommand { get; }

    public ObservableCollection<CharacterCategoryListItem> Entries { get; } = [];

    public CharacterCategoryListItem? SelectedEntry
    {
        get => _selectedEntry;
        set
        {
            if (_selectedEntry == value)
            {
                return;
            }

            _selectedEntry = value;
            OnPropertyChanged();
            OnPropertyChanged(nameof(ArchiveLabel));
            NotifyCommandsChanged();
        }
    }

    public bool ShowArchived
    {
        get => _showArchived;
        set
        {
            if (_showArchived == value)
            {
                return;
            }

            _showArchived = value;
            OnPropertyChanged();
            _reloadCommand.Execute(null);
        }
    }

    public bool CanWrite => _host.CanWrite;

    public string Heading => _host.Translate(Kind.HeadingKey);

    public string NewLabel => _host.Translate(Kind.NewKey);

    public string EditLabel => _host.Translate("skills.edit");

    public string ArchiveLabel => _host.Translate(SelectedEntry?.IsArchived == true ? "skills.unarchive" : "skills.archive");

    public string ShowArchivedLabel => _host.Translate(Kind.ShowArchivedKey);

    public string? Placeholder => Entries.Count == 0 ? _host.Translate("common.noResults") : null;

    public bool HasPlaceholder => Placeholder is not null;

    internal CharacterCategoryKind Kind { get; }

    /// <summary>The list as last loaded, with its links and create action.</summary>
    internal SirenEntity? Collection { get; private set; }

    internal void Show(SirenEntity collection, IReadOnlyList<CharacterCategoryListItem> entries)
    {
        Collection = collection;
        var selectedId = SelectedEntry?.EntryId;
        Entries.Clear();
        foreach (var entry in entries)
        {
            Entries.Add(entry);
        }

        SelectedEntry = entries.FirstOrDefault(entry => entry.EntryId == selectedId);
        OnPropertyChanged(nameof(Placeholder));
        OnPropertyChanged(nameof(HasPlaceholder));
    }

    internal void NotifyCommandsChanged()
    {
        OnPropertyChanged(nameof(CanWrite));
        NewCommand.NotifyCanExecuteChanged();
        EditCommand.NotifyCanExecuteChanged();
        ToggleArchiveCommand.NotifyCanExecuteChanged();
    }

    internal void NotifyLabelsChanged()
    {
        OnPropertyChanged(nameof(Heading));
        OnPropertyChanged(nameof(NewLabel));
        OnPropertyChanged(nameof(EditLabel));
        OnPropertyChanged(nameof(ArchiveLabel));
        OnPropertyChanged(nameof(ShowArchivedLabel));
        OnPropertyChanged(nameof(Placeholder));
    }

    private bool CanChangeSelected() => _host.CanChange && SelectedEntry is not null;
}
