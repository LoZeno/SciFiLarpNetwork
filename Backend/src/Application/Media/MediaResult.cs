namespace SciFiLarpNetwork.Backend.Application.Media;

/// <summary>The outcome of a media command; <see cref="Value"/> holds the result when it succeeded.</summary>
public sealed record MediaResult<T>(MediaOutcome Outcome, T? Value)
    where T : class;
