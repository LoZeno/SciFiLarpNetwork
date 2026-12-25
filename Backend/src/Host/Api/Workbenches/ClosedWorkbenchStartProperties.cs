namespace SciFiLarpNetwork.Backend.Api.Workbenches;

/// <param name="Succeeded">Whether the closed request had started an attempt; if not, it never will.</param>
public sealed record ClosedWorkbenchStartProperties(bool Succeeded, Guid? AttemptId);
