namespace SciFiLarpNetwork.Management.ViewModels.CharacterCategories;

/// <summary>
/// One baseline skill in the species dialog, with its count. A multi-purchase skill's count goes from 1 to 99. A saved
/// count above 1 whose skill stopped being multi-purchase may stay or be lowered, as the server allows.
/// </summary>
public sealed class BaselineSkillRowViewModel : ObservableViewModel
{
    private const int MultiPurchaseMaxCount = 99;

    private readonly int _maxCount;
    private decimal? _count;

    /// <param name="savedCount">The count the species already gives, or 0 for a newly added skill.</param>
    internal BaselineSkillRowViewModel(
        BaselineSkillChoice skill,
        int count,
        int savedCount,
        Action<BaselineSkillRowViewModel> remove)
    {
        Skill = skill;
        _count = count;
        _maxCount = skill.IsMultiPurchase ? MultiPurchaseMaxCount : Math.Max(1, savedCount);
        RemoveCommand = new DelegateCommand(() => remove(this));
    }

    internal BaselineSkillChoice Skill { get; }

    public Guid SkillId => Skill.SkillId;

    public string Title => Skill.DisplayName;

    public bool CanChangeCount => _maxCount > 1;

    public int MaxCount => _maxCount;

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

    /// <summary>The count when it is a whole number from 1 to <see cref="MaxCount"/>; otherwise
    /// <see langword="null"/>.</summary>
    internal int? ValidCount => Count is { } count && count == decimal.Truncate(count) && count >= 1 && count <= _maxCount
        ? (int)count
        : null;
}
