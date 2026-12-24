namespace SciFiLarpNetwork.Backend.Infrastructure.Datapads;

/// <summary>
/// Stops a character from guessing access codes: after <see cref="MaximumWrongCodes"/> wrong ones within
/// <see cref="Window"/>, every typed code is refused until the window has passed (WEBFORM-17). Kept in memory, since a
/// restart only forgives the last minute.
/// </summary>
internal sealed class WrongAccessCodeLimit(TimeProvider timeProvider)
{
    private const int MaximumWrongCodes = 10;

    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly Lock gate = new();
    private readonly Dictionary<Guid, Queue<DateTimeOffset>> wrongCodes = [];

    /// <summary>
    /// Whether the character may have the answer to a code just looked up. The check and the count are one step, so
    /// codes sent at the same moment cannot get more answers than the limit allows. A refused code is not counted.
    /// </summary>
    public bool Admits(Guid characterId, bool isKnownCode)
    {
        var now = timeProvider.GetUtcNow();
        lock (gate)
        {
            Forget(now - Window);
            var wrong = wrongCodes.GetValueOrDefault(characterId);
            if (wrong is { Count: >= MaximumWrongCodes })
            {
                return false;
            }

            if (!isKnownCode)
            {
                wrong ??= wrongCodes[characterId] = new Queue<DateTimeOffset>();
                wrong.Enqueue(now);
            }

            return true;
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
