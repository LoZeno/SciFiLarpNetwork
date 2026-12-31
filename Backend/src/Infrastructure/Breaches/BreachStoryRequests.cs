using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>The client requests that write a story from inside a breach.</summary>
internal sealed class BreachStoryRequests(ClientRequestStore requests)
{
    private const int Attempts = 5;

    /// <param name="attempt">Gives <see langword="null"/> when another change was saved first, and then runs again.</param>
    public static async Task<BreachStoryResult<SavedBreachStory>> RepeatedAsync(
        Func<Task<BreachStoryResult<SavedBreachStory>?>> attempt)
    {
        try
        {
            for (var tried = 0; tried < Attempts; tried++)
            {
                if (await attempt() is { } answer)
                {
                    return answer;
                }
            }
        }
        catch (Exception exception) when (exception.IsLockTimeout())
        {
            // Nothing was written, and another wait could outlast the web client's, so the hacker saves again instead.
        }

        return new(BreachStoryOutcome.ConcurrentChange);
    }

    /// <returns><see langword="null"/> for a request the server has not seen.</returns>
    public static async Task<BreachStoryResult<SavedBreachStory>?> FindAnswerAsync(IQuerySession session,
        ClientRequest request, CancellationToken cancellationToken)
    {
        var (match, first) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
        return match switch
        {
            ClientRequestMatch.New => null,
            ClientRequestMatch.Repeated when first is not null => new(BreachStoryOutcome.Succeeded, ToSaved(first)),
            ClientRequestMatch.Cancelled => new(BreachStoryOutcome.RequestCancelled),
            _ => new(BreachStoryOutcome.RequestIdInUse)
        };
    }

    /// <returns><see langword="null"/> when another change was saved first and nothing was written.</returns>
    public async Task<BreachStoryResult<SavedBreachStory>?> TrySaveAsync(IDocumentSession session, ClientRequest request,
        SavedClientRequest saved, CancellationToken cancellationToken)
    {
        requests.SaveResult(session, request, saved);
        return await session.TrySaveFirstAsync(cancellationToken) ? new(BreachStoryOutcome.Succeeded, ToSaved(saved)) : null;
    }

    public async Task<BreachStoryResult<ClosedBreachStoryRequest>> CloseAsync(OpenBreach breach, string action,
        Guid requestId, CancellationToken cancellationToken)
    {
        if (requestId == Guid.Empty)
        {
            return new(BreachStoryOutcome.InvalidRequestId);
        }

        var first = await requests.CloseAsync(breach.CharacterId, action, requestId, cancellationToken);
        return new(BreachStoryOutcome.Succeeded, new ClosedBreachStoryRequest(first is null ? null : ToSaved(first)));
    }

    private static SavedBreachStory ToSaved(SavedClientRequest result) => new(result.RecordId, result.RecordVersion);
}
