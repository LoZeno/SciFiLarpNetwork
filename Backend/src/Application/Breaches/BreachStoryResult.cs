namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <param name="Value"><see langword="null"/> after anything but a success.</param>
public sealed record BreachStoryResult<T>(BreachStoryOutcome Outcome, T? Value = null)
    where T : class;
