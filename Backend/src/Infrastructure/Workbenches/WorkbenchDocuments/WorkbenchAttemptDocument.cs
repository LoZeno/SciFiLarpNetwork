using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

/// <summary>One attempt. A completed one stays readable after the character starts another.</summary>
/// <param name="ExpiresAtUtc">From then on, an attempt that is not completed counts as stopped.</param>
/// <param name="Outcome">How it ended; <see langword="null"/> until it is completed.</param>
public sealed record WorkbenchAttemptDocument(
    Guid Id,
    Guid CharacterId,
    Workbench Workbench,
    IReadOnlyList<Guid> CardIds,
    WorkbenchMatch Match,
    CopySubjectKind? ProductKind,
    Guid? ProductSubjectId,
    bool MakesEmptyDatapad,
    bool FailureUsesUpInputs,
    DateTimeOffset StartedAtUtc,
    DateTimeOffset ReadyAtUtc,
    DateTimeOffset ExpiresAtUtc,
    bool IsCancelled,
    WorkbenchOutcome? Outcome,
    IReadOnlyList<Guid> CardIdsUsedUpElsewhere,
    Guid? ProductId)
{
    /// <summary>Whether the attempt still waits, or its result can still be asked for.</summary>
    public bool IsOpen(DateTimeOffset now) => !IsCancelled && Outcome is null && now < ExpiresAtUtc;
}
