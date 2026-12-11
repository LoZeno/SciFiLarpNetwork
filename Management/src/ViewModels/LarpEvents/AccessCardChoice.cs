namespace SciFiLarpNetwork.Management.ViewModels.LarpEvents;

/// <summary>A character offered in the access-card print dialog; every character starts ticked.</summary>
public sealed class AccessCardChoice(Guid characterId, string displayName) : ObservableViewModel
{
    private bool _isSelected = true;

    public Guid CharacterId { get; } = characterId;

    public string DisplayName { get; } = displayName;

    public bool IsSelected
    {
        get => _isSelected;
        set
        {
            if (_isSelected == value)
            {
                return;
            }

            _isSelected = value;
            OnPropertyChanged();
        }
    }
}
