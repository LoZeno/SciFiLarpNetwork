using SciFiLarpNetwork.Backend.Application.Messages;

namespace SciFiLarpNetwork.Backend.Infrastructure.Messages;

internal static class MessageResults
{
    public static MessageResult<T> Success<T>(T value)
        where T : class =>
        new(MessageOutcome.Succeeded, value, []);

    public static MessageResult<T> Failure<T>(MessageOutcome outcome, IEnumerable<string>? subjects = null)
        where T : class =>
        new(outcome, null, [.. subjects ?? []]);

    public static MessageResult<T> Failure<T>(MessageOutcome outcome, IEnumerable<Guid> subjects)
        where T : class =>
        Failure<T>(outcome, subjects.Select(id => id.ToString("D")));

    /// <summary>Carries a failure over to another result type.</summary>
    public static MessageResult<TTo> Recast<TFrom, TTo>(MessageResult<TFrom> failure)
        where TFrom : class
        where TTo : class =>
        new(failure.Outcome, null, failure.Subjects);
}
