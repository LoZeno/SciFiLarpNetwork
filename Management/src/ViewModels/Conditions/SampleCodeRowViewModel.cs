namespace SciFiLarpNetwork.Management.ViewModels.Conditions;

/// <summary>One sample code in the condition dialog.</summary>
public sealed class SampleCodeRowViewModel
{
    /// <param name="removeName">What a screen reader calls the remove button, which names the code.</param>
    internal SampleCodeRowViewModel(string code, string removeName, Action<SampleCodeRowViewModel> remove)
    {
        Code = code;
        RemoveName = removeName;
        RemoveCommand = new DelegateCommand(() => remove(this));
    }

    public string Code { get; }

    public string RemoveName { get; }

    public DelegateCommand RemoveCommand { get; }
}
