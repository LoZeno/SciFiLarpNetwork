using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Domain.Events.WorkbenchEvents;

/// <param name="CardIdsUsedUpElsewhere">The cards found used up; empty unless the outcome is
/// <see cref="WorkbenchOutcome.CardUsedUpElsewhere"/>.</param>
/// <param name="ProductId">The product made; <see langword="null"/> unless the outcome is <see cref="WorkbenchOutcome.Made"/>.</param>
public sealed record WorkbenchAttemptCompleted(
    Guid AttemptId,
    Guid CharacterId,
    WorkbenchOutcome Outcome,
    Guid[] CardIdsUsedUpElsewhere,
    Guid? ProductId,
    DateTimeOffset OccurredAtUtc);
