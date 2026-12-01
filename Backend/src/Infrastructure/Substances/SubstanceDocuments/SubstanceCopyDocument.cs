namespace SciFiLarpNetwork.Backend.Infrastructure.Substances.SubstanceDocuments;

/// <param name="PrintedBy">The recorded actor of the print: an administrator account identifier.</param>
/// <param name="ChangedBy">The recorded actor of the last deactivation or reactivation.</param>
public sealed record SubstanceCopyDocument(
    Guid Id,
    Guid SubstanceId,
    Guid PrintId,
    DateTimeOffset PrintedAtUtc,
    string? PrintedBy,
    bool IsActive,
    DateTimeOffset? ChangedAtUtc,
    string? ChangedBy)
{
    /// <summary>The copy stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
