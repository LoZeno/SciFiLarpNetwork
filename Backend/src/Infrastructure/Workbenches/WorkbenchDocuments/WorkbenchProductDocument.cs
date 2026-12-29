using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

/// <param name="OpenPickupCode">
/// The pickup code while the product can be collected, and <see langword="null"/> afterwards; unique, so no two products
/// to collect share a code, and a code is free again once its product is handed over or cancelled.
/// </param>
/// <param name="MakesEmptyDatapad">Whether printing the product creates a new empty datapad (SPEC-72).</param>
/// <param name="DatapadId">The datapad the print created; <see langword="null"/> before it and for any other product.</param>
public sealed record WorkbenchProductDocument(
    Guid Id,
    Guid CharacterId,
    Workbench Workbench,
    CopySubjectKind SubjectKind,
    Guid SubjectId,
    bool MakesEmptyDatapad,
    string PickupCode,
    string? OpenPickupCode,
    WorkbenchProductState State,
    Guid? CopyId,
    Guid? DatapadId,
    DateTimeOffset MadeAtUtc)
{
    /// <summary>The kind of card the product prints on, which for an empty datapad is not the kind of what was made.</summary>
    public CopySubjectKind CardKind => MakesEmptyDatapad ? CopySubjectKind.Datapad : SubjectKind;

    /// <summary>The product stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
