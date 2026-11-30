using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Application.Substances;

/// <param name="Ingredients">The recipe; it must be empty for an ingredient.</param>
/// <param name="ClonedFromSubstanceId">The substance being cloned; the new substance then also gets its current image.</param>
public sealed record SubstanceCreation(
    SubstanceDefinition Definition,
    IReadOnlyList<SubstanceIngredient> Ingredients,
    Guid? ClonedFromSubstanceId);
