using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Application.Substances;

public static class SubstanceCardKinds
{
    /// <summary>Ingredients print on ingredient cards; medicines, toxins and drugs on substance cards.</summary>
    public static SubstanceCardKind For(SubstanceRole role) =>
        role == SubstanceRole.Ingredient ? SubstanceCardKind.Ingredient : SubstanceCardKind.Substance;
}
