namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>The card a substance prints on, chosen by its role (<see cref="SubstanceCardKinds.For"/>).</summary>
public enum SubstanceCardKind
{
    /// <summary>The card of an ingredient, with its name on the front.</summary>
    Ingredient,

    /// <summary>The card of a medicine, toxin or drug, with its name only on the back.</summary>
    Substance
}
