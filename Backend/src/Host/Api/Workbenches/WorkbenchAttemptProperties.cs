using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Api.Workbenches;

/// <param name="SecondsLeft">The rest of the wait by the server's clock; 0 when the result can be asked for.</param>
/// <param name="Outcome">How the attempt ended; <see langword="null"/> until it is completed.</param>
/// <param name="PickupCode">The code to collect the product with; set only when a product was made.</param>
public sealed record WorkbenchAttemptProperties(
    Guid AttemptId,
    DateTimeOffset StartedAtUtc,
    int SecondsLeft,
    WorkbenchOutcome? Outcome,
    string? PickupCode);
