using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Application.Substances;

public sealed record SubstanceTypeSummary(Guid SubstanceTypeId, string Name, SubstanceRole Role, bool IsArchived, long Version);
