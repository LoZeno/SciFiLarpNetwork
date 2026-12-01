namespace SciFiLarpNetwork.Management.Api.Substances;

/// <param name="Role">The type's fixed role: <c>ingredient</c>, <c>medicine</c>, <c>toxin</c> or <c>drug</c>.</param>
internal sealed record SubstanceTypeProperties(Guid SubstanceTypeId, string Name, string Role, bool IsArchived, long Version);
