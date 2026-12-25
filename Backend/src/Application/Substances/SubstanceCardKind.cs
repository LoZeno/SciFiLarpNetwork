namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <summary>The card a substance prints on, chosen by its role (<see cref="SubstanceCardKinds.For"/>).</summary>
public enum SubstanceCardKind
{
    /// <summary>The card of an ingredient.</summary>
    Ingredient,

    /// <summary>The card of a medicine, toxin or drug.</summary>
    Substance
}
