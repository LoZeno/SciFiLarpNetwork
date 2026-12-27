namespace SciFiLarpNetwork.Management.ViewModels.HackingPlugs;

/// <summary>A kind or usage mode in a drop-down list.</summary>
/// <param name="Value">The value as the API names it.</param>
public sealed record HackingPlugOption(string Value, string Name)
{
    public override string ToString() => Name;
}
