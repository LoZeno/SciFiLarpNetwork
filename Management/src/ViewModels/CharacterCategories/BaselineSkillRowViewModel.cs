namespace SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

/// <summary>One baseline skill in the species dialog, with its count. Only a multi-purchase skill's count can change.</summary>
public sealed class BaselineSkillRowViewModel : ObservableViewModel
{
    private decimal? _count;

    internal BaselineSkillRowViewModel(BaselineSkillChoice skill, int count, Action<BaselineSkillRowViewModel> remove)
    {
        Skill = skill;
        _count = count;
        RemoveCommand = new DelegateCommand(() => remove(this));
    }

    internal BaselineSkillChoice Skill { get; }

    public Guid SkillId => Skill.SkillId;

    public string Title => Skill.DisplayName;

    public bool CanChangeCount => Skill.IsMultiPurchase;

    public DelegateCommand RemoveCommand { get; }

    public decimal? Count
    {
        get => _count;
        set
        {
            if (_count == value)
            {
                return;
            }

            _count = value;
            OnPropertyChanged();
        }
    }

    /// <summary>The count when it is a whole number from 1 to 99, and 1 for a skill that is not multi-purchase;
    /// otherwise <see langword="null"/>.</summary>
    internal int? ValidCount => Count is { } count && count == decimal.Truncate(count) && count is >= 1 and <= 99 &&
                                (CanChangeCount || count == 1)
        ? (int)count
        : null;
}
