using System.Collections.ObjectModel;
using System.Text.Json.Nodes;
using SciFiLarpNetwork.Management.Api.Players;

namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <summary>
/// The networks section of the character dialog: the character's networks with their inboxes, the networks that can
/// be added, and the warnings about several group networks or several inboxes. A PC always has the default network;
/// only an NPC can remove it.
/// </summary>
public sealed class CharacterNetworksViewModel : ObservableViewModel
{
    private readonly Func<string> _characterName;
    private readonly Dictionary<Guid, InboxProperties> _savedInboxes = [];
    private IReadOnlyList<NetworkChoice> _networks = [];
    private NetworkChoice? _defaultNetwork;
    private NetworkChoice? _selectedAddable;
    private string? _firstSavedInboxName;
    private bool _hasDefaultNetwork = true;
    private bool _isNpc;

    internal CharacterNetworksViewModel(Func<string> characterName)
    {
        _characterName = characterName;
        AddNetworkCommand = new DelegateCommand(AddSelected, () => SelectedAddable is not null);
    }

    public ObservableCollection<CharacterNetworkRowViewModel> Rows { get; } = [];

    public ObservableCollection<NetworkChoice> Addable { get; } = [];

    public DelegateCommand AddNetworkCommand { get; }

    public NetworkChoice? SelectedAddable
    {
        get => _selectedAddable;
        set
        {
            if (_selectedAddable == value)
            {
                return;
            }

            _selectedAddable = value;
            OnPropertyChanged();
            AddNetworkCommand.NotifyCanExecuteChanged();
        }
    }

    public bool HasNoDefaultNetwork => _defaultNetwork is null;

    public bool HasNoNetworks => Rows.Count == 0;

    public bool HasManyGroupNetworksWarning => Rows.Count(row => !row.IsDefaultNetwork) > 1;

    public bool HasManyInboxesWarning => Rows.Count(row => row.HasInbox) > 1;

    /// <summary>
    /// Shows the character's networks and inboxes, or for a new character (<paramref name="character"/>
    /// <see langword="null"/>) the default network with the default inbox rules.
    /// </summary>
    /// <param name="networks">Every network, including disabled ones.</param>
    internal void Load(IReadOnlyList<NetworkChoice> networks, CharacterProperties? character, bool isNpc)
    {
        _networks = networks;
        _defaultNetwork = networks.FirstOrDefault(network => network.IsDefault);
        _isNpc = isNpc;
        _savedInboxes.Clear();
        foreach (var inbox in character?.Inboxes ?? [])
        {
            _savedInboxes[inbox.NetworkId] = inbox;
        }

        _hasDefaultNetwork = character?.HasDefaultNetwork ?? true;
        Rows.Clear();
        if (character is null)
        {
            if (_defaultNetwork is { } defaultNetwork)
            {
                Add(defaultNetwork, isStored: false);
            }
        }
        else
        {
            LoadSavedRows(character);
        }

        _firstSavedInboxName = Rows.Where(row => row.HasSavedInbox).Select(row => row.InboxName).FirstOrDefault()
                               ?? character?.Inboxes.Select(inbox => inbox.Name).FirstOrDefault();
        Refresh();
    }

    /// <summary>Applies a PC/NPC change: a PC gets the default network back, and only an NPC can remove it.</summary>
    internal void SetNpc(bool isNpc)
    {
        _isNpc = isNpc;
        if (!isNpc && _defaultNetwork is { } defaultNetwork && Rows.All(row => !row.IsDefaultNetwork))
        {
            _hasDefaultNetwork = true;
            Add(defaultNetwork, isStored: false);
        }

        Refresh();
    }

    /// <summary>Updates the suggested inbox names after the character name changes.</summary>
    internal void CharacterNameChanged() => Suggest();

    /// <summary>Whether every inbox that will be saved has a level the API can store.</summary>
    internal bool HasValidLevels => Rows.Where(row => row.CanEditInbox).All(row => ProtectionLevels.IsValid(row.ProtectionLevel));

    /// <summary>Writes the networks and inboxes; check <see cref="HasValidLevels"/> first.</summary>
    internal void WriteBody(JsonObject body)
    {
        var inboxes = new JsonArray();
        foreach (var row in Rows.Where(row => row.CanEditInbox))
        {
            inboxes.Add(new JsonObject
            {
                ["networkId"] = row.NetworkId,
                ["isOpen"] = row.HasInbox,
                ["name"] = row.InboxName,
                ["protectionLevel"] = (int)(row.ProtectionLevel ?? 0)
            });
        }

        body["hasDefaultNetwork"] = !_isNpc || _hasDefaultNetwork;
        body["networkIds"] = new JsonArray([.. Rows.Where(row => row.IsStored).Select(row => (JsonNode?)row.NetworkId)]);
        body["inboxes"] = inboxes;
    }

    private void LoadSavedRows(CharacterProperties character)
    {
        if (_defaultNetwork is { } defaultNetwork && character.HasDefaultNetwork &&
            !character.NetworkIds.Contains(defaultNetwork.NetworkId))
        {
            Rows.Add(NewRow(defaultNetwork, isStored: false, hasInbox: OpenSavedInbox(defaultNetwork.NetworkId)));
        }

        foreach (var networkId in character.NetworkIds)
        {
            if (_networks.FirstOrDefault(network => network.NetworkId == networkId) is { } network)
            {
                Rows.Add(NewRow(network, isStored: true, hasInbox: OpenSavedInbox(networkId)));
            }
        }
    }

    private bool OpenSavedInbox(Guid networkId) => _savedInboxes.GetValueOrDefault(networkId)?.IsOpen ?? false;

    private void AddSelected()
    {
        if (SelectedAddable is not { } network)
        {
            return;
        }

        if (network.IsDefault)
        {
            _hasDefaultNetwork = true;
        }

        Add(network, isStored: !network.IsDefault);
        Refresh();
    }

    /// <summary>
    /// Adds a network with the default inbox rules: the default network's inbox is ticked only when it is the only
    /// network, and the first non-default network's inbox is ticked, which unticks a default network inbox that is
    /// not saved and that the administrator has not changed.
    /// </summary>
    private void Add(NetworkChoice network, bool isStored)
    {
        bool hasInbox;
        if (network.IsDefault)
        {
            hasInbox = Rows.Count == 0;
        }
        else
        {
            hasInbox = Rows.All(row => row.IsDefaultNetwork);
            if (hasInbox)
            {
                foreach (var row in Rows.Where(row => row is { IsDefaultNetwork: true, HasSavedInbox: false, IsInboxTouched: false }))
                {
                    row.SetInboxByDefault(false);
                }
            }
        }

        var added = NewRow(network, isStored, hasInbox);
        if (network.IsDefault)
        {
            Rows.Insert(0, added);
        }
        else
        {
            Rows.Add(added);
        }
    }

    private CharacterNetworkRowViewModel NewRow(NetworkChoice network, bool isStored, bool hasInbox) =>
        new(network, isStored, _savedInboxes.GetValueOrDefault(network.NetworkId), hasInbox, Remove, RowChanged);

    private void Remove(CharacterNetworkRowViewModel row)
    {
        if (row.IsDefaultNetwork)
        {
            _hasDefaultNetwork = false;
        }

        Rows.Remove(row);
        Refresh();
    }

    private void Refresh()
    {
        foreach (var row in Rows)
        {
            row.CanRemove = !row.IsDefaultNetwork || _isNpc;
        }

        RefreshAddable();
        OnPropertyChanged(nameof(HasNoDefaultNetwork));
        OnPropertyChanged(nameof(HasNoNetworks));
        OnPropertyChanged(nameof(HasManyGroupNetworksWarning));
        RowChanged();
    }

    private void RowChanged()
    {
        Suggest();
        OnPropertyChanged(nameof(HasManyInboxesWarning));
    }

    private void RefreshAddable()
    {
        var shown = Rows.Select(row => row.NetworkId).ToHashSet();
        Addable.Clear();
        foreach (var network in _networks.Where(network =>
                     !shown.Contains(network.NetworkId) && network.IsEnabled && (!network.IsDefault || _isNpc)))
        {
            Addable.Add(network);
        }

        SelectedAddable = Addable.FirstOrDefault();
    }

    /// <summary>
    /// The first inbox name of the character: a saved one, else the first name the administrator typed for a ticked
    /// inbox, else one made from the character name.
    /// </summary>
    private void Suggest()
    {
        var suggestion = _firstSavedInboxName
                         ?? Rows.FirstOrDefault(row => row is { IsNameTyped: true, HasInbox: true })?.InboxName
                         ?? InboxNameSuggestions.FromCharacterName(_characterName());
        foreach (var row in Rows)
        {
            row.Suggest(suggestion);
        }
    }
}
