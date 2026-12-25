using SciFiLarpNetwork.Backend.Domain.Workbenches;

namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <param name="Product">Set only when <paramref name="Outcome"/> is <see cref="WorkbenchOutcome.Made"/>.</param>
public sealed record WorkbenchResult(WorkbenchOutcome Outcome, MadeProduct? Product);
