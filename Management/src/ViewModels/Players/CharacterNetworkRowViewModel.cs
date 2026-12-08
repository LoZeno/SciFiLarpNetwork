namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <summary>
/// One network of the character in the character dialog, with its inbox. A row for the default network is not
/// stored on the character unless the network was stored before it became the default.
/// </summary>
public sealed class CharacterNetworkRowViewModel : ObservableViewModel
{
    private readonly Action _changed;
    private bool _hasInbox;
    private string _inboxName;
    private bool _canRemove;

    internal CharacterNetworkRowViewModel(
        NetworkChoice network,
        bool isStored,
        string? savedInboxName,
        bool hasInbox,
        Action<CharacterNetworkRowViewModel> remove,
        Action changed)
    {
        Network = network;
        IsStored = isStored;
        HasSavedInbox = savedInboxName is not null;
        _inboxName = savedInboxName ?? string.Empty;
        _hasInbox = hasInbox;
        _changed = changed;
        RemoveCommand = new DelegateCommand(() => remove(this));
    }

    internal NetworkChoice Network { get; }

    public Guid NetworkId => Network.NetworkId;

    public string Title => Network.Title;

    public bool IsDefaultNetwork => Network.IsDefault;

    /// <summary>Whether the network is stored on the character, rather than included as the default network.</summary>
    internal bool IsStored { get; }

    /// <summary>Whether the character already has an inbox in this network, open or closed.</summary>
    public bool HasSavedInbox { get; }

    /// <summary>Whether the administrator changed the Inbox checkbox.</summary>
    internal bool IsInboxTouched { get; private set; }

    /// <summary>Whether the administrator typed the inbox name, so it no longer follows the suggestion.</summary>
    internal bool IsNameTyped { get; private set; }

    public DelegateCommand RemoveCommand { get; }

    public bool HasInbox
    {
        get => _hasInbox;
        set
        {
            IsInboxTouched = true;
            SetInbox(value);
        }
    }

    public string InboxName
    {
        get => _inboxName;
        set
        {
            if (_inboxName == value)
            {
                return;
            }

            IsNameTyped = true;
            _inboxName = value;
            OnPropertyChanged();
            _changed();
        }
    }

    public bool CanEditInboxName => HasInbox || HasSavedInbox;

    public bool CanRemove
    {
        get => _canRemove;
        internal set
        {
            if (_canRemove == value)
            {
                return;
            }

            _canRemove = value;
            OnPropertyChanged();
        }
    }

    /// <summary>Whether the inbox name follows the suggestion: it is neither saved nor typed.</summary>
    internal bool FollowsSuggestion => !HasSavedInbox && !IsNameTyped;

    /// <summary>Ticks or unticks the Inbox checkbox by a default rule, not by the administrator.</summary>
    internal void SetInboxByDefault(bool value) => SetInbox(value);

    internal void Suggest(string name)
    {
        if (!FollowsSuggestion || _inboxName == name)
        {
            return;
        }

        _inboxName = name;
        OnPropertyChanged(nameof(InboxName));
    }

    private void SetInbox(bool value)
    {
        if (_hasInbox == value)
        {
            return;
        }

        _hasInbox = value;
        OnPropertyChanged(nameof(HasInbox));
        OnPropertyChanged(nameof(CanEditInboxName));
        _changed();
    }
}
