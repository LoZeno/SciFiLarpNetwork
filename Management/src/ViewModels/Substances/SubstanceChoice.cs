namespace SciFiLarpNetwork.Management.ViewModels.Substances;

/// <summary>
/// A substance type, rarity or substance offered in a list; <see cref="Id"/> is <see langword="null"/> for “all types”.
/// </summary>
/// <param name="Role">The role of a substance type or substance, for example <c>ingredient</c>; none for rarities.</param>
public sealed record SubstanceChoice(Guid? Id, string Name, string? Role = null)
{
    public override string ToString() => Name;
}
