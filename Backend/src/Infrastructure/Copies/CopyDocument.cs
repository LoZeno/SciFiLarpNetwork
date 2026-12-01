using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Infrastructure.Copies;

/// <param name="PrintedBy">The recorded actor of the print: an administrator account identifier.</param>
/// <param name="ChangedBy">The recorded actor of the last deactivation or reactivation.</param>
public sealed record CopyDocument(
    Guid Id,
    CopySubjectKind Kind,
    Guid SubjectId,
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
