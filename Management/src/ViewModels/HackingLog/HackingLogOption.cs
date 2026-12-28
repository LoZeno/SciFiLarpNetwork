namespace SciFiLarpNetwork.Management.ViewModels.HackingLog;

/// <summary>One choice of a filter.</summary>
/// <param name="Value">The value sent to the API; <see langword="null"/> for the choice that filters nothing.</param>
public sealed record HackingLogOption<T>(T? Value, string DisplayName)
{
    public override string ToString() => DisplayName;
}
