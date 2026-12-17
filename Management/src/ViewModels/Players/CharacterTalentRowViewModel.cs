namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <summary>
/// One of the character's talents. A baseline talent comes from the character type and cannot be removed;
/// a picked talent can be removed only while no skill is bought through it.
/// </summary>
public sealed class CharacterTalentRowViewModel : ObservableViewModel
{
    private bool _isAffected;

    internal CharacterTalentRowViewModel(
        Guid talentId,
        string title,
        bool isPicked,
        bool isBaseline,
        Action<CharacterTalentRowViewModel> remove,
        Func<CharacterTalentRowViewModel, bool> canRemove)
    {
        TalentId = talentId;
        Title = title;
        IsPicked = isPicked;
        IsBaseline = isBaseline;
        RemoveCommand = new DelegateCommand(() => remove(this), () => !isBaseline && canRemove(this));
    }

    public Guid TalentId { get; }

    public string Title { get; }

    /// <summary>Whether the talent was picked by hand; only picked talents are sent when saving.</summary>
    public bool IsPicked { get; }

    public bool IsBaseline { get; }

    public bool CanRemove => !IsBaseline;

    /// <summary>Whether the last refused save is about this talent.</summary>
    public bool IsAffected
    {
        get => _isAffected;
        internal set
        {
            if (_isAffected == value)
            {
                return;
            }

            _isAffected = value;
            OnPropertyChanged();
        }
    }

    public DelegateCommand RemoveCommand { get; }
}
