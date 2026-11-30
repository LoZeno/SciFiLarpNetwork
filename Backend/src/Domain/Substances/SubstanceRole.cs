namespace SciFiLarpNetwork.Backend.Domain.Substances;

/// <summary>
/// The fixed game role of a substance type. Workbenches and identification screens accept substances by role, never by
/// type name.
/// </summary>
public enum SubstanceRole
{
    Ingredient,
    Medicine,
    Toxin,
    Drug
}
