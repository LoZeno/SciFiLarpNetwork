using SciFiLarpNetwork.Backend.Domain.Copies;
using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;

/// <summary>Starts a product's stream. The product waits for a game master to print its card.</summary>
/// <param name="PickupCode">What the player shows to collect it, without separators.</param>
public sealed record WorkbenchProductMade(
    Guid ProductId,
    Guid AttemptId,
    Guid CharacterId,
    Workbench Workbench,
    CopySubjectKind SubjectKind,
    Guid SubjectId,
    string PickupCode,
    DateTimeOffset OccurredAtUtc);
