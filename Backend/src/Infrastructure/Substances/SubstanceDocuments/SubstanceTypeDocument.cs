using SciFiLarpNetwork.Backend.Domain.Substances;

namespace SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

public sealed record SubstanceTypeDocument(Guid Id, string Name, string NormalizedName, SubstanceRole Role, bool IsArchived)
{
    /// <summary>The substance type stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
