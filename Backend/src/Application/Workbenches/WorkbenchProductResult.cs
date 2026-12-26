namespace SciFiLarpNetwork.Backend.Application.Workbenches;

/// <param name="Product">Set only when <paramref name="Outcome"/> is <see cref="WorkbenchProductOutcome.Succeeded"/>.</param>
public sealed record WorkbenchProductResult(WorkbenchProductOutcome Outcome, WorkbenchProductSummary? Product);
