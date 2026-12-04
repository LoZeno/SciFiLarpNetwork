namespace SciFiLarpNetwork.Management.ViewModels.EventPrints;

/// <summary>A subject kind or a type offered in a list; a type's <see cref="Id"/> is <see langword="null"/> for “all types”.</summary>
/// <param name="Value">The API's name for a kind, for example <c>item</c>; empty for a type.</param>
public sealed record EventPrintChoice(string Value, Guid? Id, string Name)
{
    public override string ToString() => Name;
}
