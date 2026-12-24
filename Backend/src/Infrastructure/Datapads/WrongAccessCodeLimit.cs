using SciFiLarpNetwork.Backend.Domain.Datapads;

namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>
/// Stops a character from guessing access codes: after <see cref="MaximumWrongCodes"/> wrong ones within
/// <see cref="DatapadAccessCodes.WrongCodeWindow"/>, every typed code is refused until the window has passed (WEBFORM-17). Kept in memory, since a
/// restart only forgives the last minute.
/// </summary>
internal sealed class WrongAccessCodeLimit(TimeProvider timeProvider)
{
    private const int MaximumWrongCodes = 10;

    private readonly Lock gate = new();
    private readonly Dictionary<Guid, Queue<DateTimeOffset>> wrongCodes = [];

    /// <summary>
    /// How long the character must wait for the answer to a code just looked up; <see langword="null"/> when it may have
    /// it now. The check and the count are one step, so codes sent at the same moment cannot get more answers than the
    /// limit allows. A refused code is not counted.
    /// </summary>
    public TimeSpan? WaitFor(Guid characterId, bool isKnownCode)
    {
        var now = timeProvider.GetUtcNow();
        lock (gate)
        {
            Forget(now - DatapadAccessCodes.WrongCodeWindow);
            var wrong = wrongCodes.GetValueOrDefault(characterId);
            if (wrong is { Count: >= MaximumWrongCodes })
            {
                return wrong.Peek() + DatapadAccessCodes.WrongCodeWindow - now;
            }

            if (!isKnownCode)
            {
                wrong ??= wrongCodes[characterId] = new Queue<DateTimeOffset>();
                wrong.Enqueue(now);
            }

            return null;
        }
    }

    private void Forget(DateTimeOffset until)
    {
        foreach (var (characterId, wrong) in wrongCodes)
        {
            while (wrong.TryPeek(out var oldest) && oldest <= until)
            {
                wrong.Dequeue();
            }

            if (wrong.Count == 0)
            {
                wrongCodes.Remove(characterId);
            }
        }
    }
}
