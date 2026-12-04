using SciFiLarpNetwork.Backend.Domain.Copies;

namespace SciFiLarpNetwork.Backend.Application.EventPrints;

/// <param name="Detail">The type name of an item or substance, or the access code of a datapad.</param>
/// <param name="IsArchived">The subject was archived after it was added, so it is left out of prints.</param>
public sealed record EventPrintEntrySummary(
    CopySubjectKind Kind,
    Guid SubjectId,
    string Name,
    string Detail,
    int Copies,
    bool IsArchived);
