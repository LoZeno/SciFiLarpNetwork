using System.Collections.ObjectModel;

namespace SciFiLarpNetwork.Management.ViewModels.ContentTrees;

/// <summary>A folder or file shown in the tree. Opening or closing a folder is remembered by its <see cref="ContentTreeState"/>.</summary>
public sealed class ContentTreeNode : ObservableViewModel
{
    private readonly Action<Guid, bool> _expansionChanged;
    private bool _isExpanded;

    internal ContentTreeNode(ContentTreeEntry entry, bool isExpanded, Action<Guid, bool> expansionChanged)
    {
        Entry = entry;
        _isExpanded = isExpanded;
        _expansionChanged = expansionChanged;
    }

    public ContentTreeEntry Entry { get; }

    public Guid Id => Entry.Id;

    public bool IsFolder => Entry.IsFolder;

    public string DisplayName => Entry.DisplayName;

    public bool IsDeleted => Entry.IsDeleted;

    public ObservableCollection<ContentTreeNode> Children { get; } = [];

    public bool IsExpanded
    {
        get => _isExpanded;
        set
        {
            if (_isExpanded == value)
            {
                return;
            }

            _isExpanded = value;
            OnPropertyChanged();
            _expansionChanged(Id, value);
        }
    }
}
