namespace SciFiLarpNetwork.Management.ViewModels.Players;

/// <summary>
/// One of the character's talents. A baseline talent comes from the species or character type and cannot be removed;
/// a picked talent can be removed only while no skill is bought through it.
/// </summary>
public sealed class CharacterTalentRowViewModel
{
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

    public DelegateCommand RemoveCommand { get; }
}
