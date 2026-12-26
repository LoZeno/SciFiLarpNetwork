using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <summary>A product as the character that made it sees it.</summary>
public sealed record CharacterProduct(
    string Name,
    Workbench Workbench,
    string PickupCode,
    WorkbenchProductState State,
    DateTimeOffset MadeAtUtc);
