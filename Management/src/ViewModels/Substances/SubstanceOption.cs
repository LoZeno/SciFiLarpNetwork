namespace SciFiLarpNetwork.Management.ViewModels.Substances;

/// <summary>A fixed value offered in a list, such as a role or a use mode, with its localized name.</summary>
/// <param name="Value">The value the API uses, for example <c>contact</c>.</param>
public sealed record SubstanceOption(string Value, string Name)
{
    public override string ToString() => Name;
}
