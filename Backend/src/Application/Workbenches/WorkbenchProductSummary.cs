using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <param name="CardKind">The kind of card it prints on; products of different kinds print separately. An item that makes an
/// empty datapad prints on a datapad card (SPEC-72).</param>
/// <param name="SubjectId">The item or substance that was made.</param>
/// <param name="CopyId">The product's printed card; <see langword="null"/> until it is printed.</param>
/// <param name="DatapadId">The datapad its print created; <see langword="null"/> before it and for any other product.</param>
public sealed record WorkbenchProductSummary(
    Guid ProductId,
    DateTimeOffset MadeAtUtc,
    Guid CharacterId,
    string CharacterName,
    Workbench Workbench,
    CopySubjectKind CardKind,
    Guid SubjectId,
    string ProductName,
    string PickupCode,
    WorkbenchProductState State,
    Guid? CopyId,
    Guid? DatapadId);
