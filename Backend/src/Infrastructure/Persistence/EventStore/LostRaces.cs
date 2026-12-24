using JasperFx;
using JasperFx.Events;

namespace SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

/// <summary>
/// For small idempotent marks appended to one stream from several devices: two saved at the same moment race for the
/// stream's next version, and the loser has written nothing.
/// </summary>
internal static class LostRaces
{
    private const int MaximumAttempts = 10;

    /// <summary>
    /// Runs <paramref name="attempt"/> again from fresh state each time it loses such a race, up to 10 times before the
    /// failure is let through. Each attempt must open its own session.
    /// </summary>
    public static async Task<TResult> RetriedAsync<TResult>(Func<Task<TResult>> attempt)
    {
        for (var tried = 1; ; tried++)
        {
            try
            {
                return await attempt();
            }
            catch (Exception exception) when (tried < MaximumAttempts &&
                exception is ConcurrencyException or ExistingStreamIdCollisionException)
            {
                // Another mark was saved first; nothing of this one was written.
            }
        }
    }
}
