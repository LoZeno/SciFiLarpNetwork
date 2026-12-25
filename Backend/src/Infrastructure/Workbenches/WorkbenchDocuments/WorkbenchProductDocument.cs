using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Infrastructure.Workbenches.WorkbenchDocuments;

/// <param name="OpenPickupCode">
/// The pickup code while the product can be collected, and <see langword="null"/> afterwards; unique, so no two products
/// to collect share a code, and a code is free again once its product is handed over or cancelled.
/// </param>
public sealed record WorkbenchProductDocument(
    Guid Id,
    Guid CharacterId,
    Workbench Workbench,
    CopySubjectKind SubjectKind,
    Guid SubjectId,
    string PickupCode,
    string? OpenPickupCode,
    WorkbenchProductState State,
    Guid? CopyId,
    DateTimeOffset MadeAtUtc)
{
    /// <summary>The product stream version, set by Marten for aggregate projection documents.</summary>
    public long Version { get; set; }
}
