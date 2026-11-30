namespace SciFiLarpNetwork.Management.Api.Substances;

internal sealed record SubstanceIngredientProperties(Guid SubstanceId, string Name, int Quantity, bool IsArchived);
