namespace SciFiLarpNetwork.Backend.Application.Messages;

/// <summary>The outcome of a message command or query; <see cref="Value"/> holds the result when it succeeded.</summary>
/// <param name="Subjects">
/// What a failed outcome is about: inbox or character identifiers in the <c>D</c> format, or addresses as given.
/// </param>
public sealed record MessageResult<T>(MessageOutcome Outcome, T? Value, IReadOnlyList<string> Subjects)
    where T : class;
