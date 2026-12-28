namespace SciFiLarpNetwork.Management.ViewModels.CardPrints;

/// <summary>One card offered in the print dialog.</summary>
public sealed class CardPrintChoice(Guid id, string displayName, bool isSelected) : ObservableViewModel
{
    private bool _isSelected = isSelected;

    public Guid Id { get; } = id;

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
