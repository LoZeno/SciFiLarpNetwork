using JasperFx;
using Marten;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests.ClientRequestDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;

/// <summary>
/// Remembers client request ids, so a command sent again after a lost reply returns its first result (see "Client
/// request ids" in the event-sourced domain document). The result is inserted in the command's own session: it commits
/// with the change or not at all, and of two copies of one request only one can insert it.
/// </summary>
internal sealed class ClientRequestStore(AttributedSessionFactory sessions, TimeProvider timeProvider)
{
    public static async Task<(ClientRequestMatch Match, SavedClientRequest? First)> FindAsync(
        IQuerySession session,
        ClientRequest request,
        CancellationToken cancellationToken) =>
        await session.LoadAsync<ClientRequestDocument>(request.Key, cancellationToken) switch
        {
            null => (ClientRequestMatch.New, null),
            { State: ClientRequestState.Cancelled } => (ClientRequestMatch.Cancelled, null),
            { } saved when saved.Fingerprint == request.Fingerprint => (ClientRequestMatch.Repeated, ToSaved(saved)),
            _ => (ClientRequestMatch.DifferentContent, null)
        };

    /// <summary>
    /// Adds the first result to the command's session. Saving the session then throws
    /// <see cref="DocumentAlreadyExistsException"/> when another copy of the request, or its closing, was saved first.
    /// </summary>
    public void SaveResult(IDocumentSession session, ClientRequest request, SavedClientRequest result) =>
        session.Insert(new ClientRequestDocument(request.Key, ClientRequestState.Succeeded, request.Fingerprint,
            result.RecordId, result.RecordVersion, timeProvider.GetUtcNow()));

    /// <returns>The request's first result, or <see langword="null"/> when it changed nothing and now never will.</returns>
    public async Task<SavedClientRequest?> CloseAsync(
        Guid ownerId,
        string action,
        Guid requestId,
        CancellationToken cancellationToken)
    {
        var key = ClientRequest.KeyOf(ownerId, action, requestId);
        if (await LoadAsync(key, cancellationToken) is { } known)
        {
            return ToSaved(known);
        }

        await using var session = sessions.OpenSession(ownerId.ToString("D"));
        session.Insert(new ClientRequestDocument(key, ClientRequestState.Cancelled, null, null, null, timeProvider.GetUtcNow()));
        try
        {
            await session.SaveChangesAsync(cancellationToken);
            return null;
        }
        catch (DocumentAlreadyExistsException)
        {
            return await LoadAsync(key, cancellationToken) is { } first ? ToSaved(first) : null;
        }
    }

    private async Task<ClientRequestDocument?> LoadAsync(string key, CancellationToken cancellationToken)
    {
        await using var query = sessions.QuerySession();
        return await query.LoadAsync<ClientRequestDocument>(key, cancellationToken);
    }

    private static SavedClientRequest? ToSaved(ClientRequestDocument document) =>
        document is { RecordId: { } recordId, RecordVersion: { } version } ? new SavedClientRequest(recordId, version) : null;
}
