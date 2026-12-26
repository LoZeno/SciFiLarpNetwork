using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <param name="SubjectKind">Whether an item or a substance was made; the two print separately.</param>
/// <param name="CopyId">The product's printed card; <see langword="null"/> until it is printed.</param>
public sealed record WorkbenchProductSummary(
    Guid ProductId,
    DateTimeOffset MadeAtUtc,
    Guid CharacterId,
    string CharacterName,
    Workbench Workbench,
    CopySubjectKind SubjectKind,
    Guid SubjectId,
    string ProductName,
    string PickupCode,
    WorkbenchProductState State,
    Guid? CopyId);
