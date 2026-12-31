namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <param name="Refusal"><see langword="null"/> when there is a value.</param>
/// <param name="Value"><see langword="null"/> after any refusal.</param>
public sealed record BreachContentResult<T>(BreachNodeRefusal? Refusal, T? Value = null)
    where T : class;
