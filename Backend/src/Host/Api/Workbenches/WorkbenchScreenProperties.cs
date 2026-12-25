namespace SciFiLarpNetwork.Backend.Api.Workbenches;

/// <param name="FailureUsesUpCards">Whether a mix that makes nothing would use up its cards now, so the bench can say so.</param>
/// <param name="MaximumCards">The most cards a mix can hold.</param>
public sealed record WorkbenchScreenProperties(string Title, bool FailureUsesUpCards, int MaximumCards);
