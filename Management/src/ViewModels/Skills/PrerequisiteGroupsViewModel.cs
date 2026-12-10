using System.Collections.ObjectModel;

namespace SciFiLarpNetwork.Management.ViewModels.Skills;

/// <summary>
/// The requirement groups of a skill or a talent, edited the same way in both dialogs: every group must be met, by
/// any one of its members.
/// </summary>
public sealed class PrerequisiteGroupsViewModel
{
    private readonly PrerequisiteGroupLabels _labels;
    private readonly Action _changed;

    /// <param name="changed">Called after any group or member is added or removed.</param>
    internal PrerequisiteGroupsViewModel(
        IReadOnlyList<PrerequisiteCandidate> candidates,
        PrerequisiteGroupLabels labels,
        Action changed)
    {
        Candidates = candidates;
        _labels = labels;
        _changed = changed;
        AddGroupCommand = new DelegateCommand(() => AddGroup([]));
    }

    /// <summary>Every entry a group may hold, archived ones included.</summary>
    public IReadOnlyList<PrerequisiteCandidate> Candidates { get; private set; }

    public ObservableCollection<PrerequisiteGroupViewModel> Groups { get; } = [];

    public DelegateCommand AddGroupCommand { get; }

    public string AddGroupLabel => _labels.AddGroup;

    /// <summary>The names of the archived members, each once, in order of appearance.</summary>
    public IReadOnlyList<string> ArchivedNames =>
        Groups
            .SelectMany(group => group.Members)
            .Where(member => member.Candidate.IsArchived)
            .Select(member => member.Candidate.Name)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

    /// <summary>Replaces the candidates and removes every group, whose members came from the old candidates.</summary>
    internal void ReplaceCandidates(IReadOnlyList<PrerequisiteCandidate> candidates)
    {
        Candidates = candidates;
        Load([]);
    }

    /// <summary>Replaces the groups; identifiers that are not candidates are left out.</summary>
    internal void Load(IEnumerable<IEnumerable<Guid>> groups)
    {
        Groups.Clear();
        foreach (var group in groups)
        {
            AddGroup(group
                .Select(id => Candidates.FirstOrDefault(candidate => candidate.Id == id))
                .OfType<PrerequisiteCandidate>());
        }

        OnChanged();
    }

    internal Guid[][] ToRequest() =>
        Groups.Select(group => group.Members.Select(member => member.Candidate.Id).ToArray()).ToArray();

    private void AddGroup(IEnumerable<PrerequisiteCandidate> members)
    {
        var group = new PrerequisiteGroupViewModel(Candidates, _labels, RemoveGroup, OnChanged);
        Groups.Add(group);
        foreach (var member in members)
        {
            group.AddMember(member);
        }

        OnChanged();
    }

    private void RemoveGroup(PrerequisiteGroupViewModel group)
    {
        Groups.Remove(group);
        OnChanged();
    }

    private void OnChanged()
    {
        for (var index = 0; index < Groups.Count; index++)
        {
            Groups[index].Number = index + 1;
        }

        _changed();
    }
}
