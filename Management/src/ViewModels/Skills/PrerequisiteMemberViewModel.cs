namespace SciFiLarpNetwork.Management.ViewModels.Skills;

public sealed class PrerequisiteMemberViewModel
{
    internal PrerequisiteMemberViewModel(
        PrerequisiteCandidate candidate,
        string removeLabel,
        Action<PrerequisiteMemberViewModel> remove)
    {
        Candidate = candidate;
        RemoveLabel = removeLabel;
        RemoveCommand = new DelegateCommand(() => remove(this));
    }

    public PrerequisiteCandidate Candidate { get; }

    public string RemoveLabel { get; }

    public DelegateCommand RemoveCommand { get; }
}
