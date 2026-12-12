using Marten;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn.CharacterSessionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;

internal sealed class NetworkSignInService(
    AttributedSessionFactory sessions,
    IAccessCodeService accessCodes,
    ICharacterSessionService characterSessions,
    IGameDayClock gameDayClock,
    TimeProvider timeProvider) : INetworkSignInService
{
    public async Task<NetworkSignInResult> SignInWithAccessCodeAsync(
        Guid deviceId,
        Guid networkId,
        string accessCode,
        CancellationToken cancellationToken = default)
    {
        await characterSessions.EndDeviceSessionsAsync(deviceId, CharacterSessionEndReason.SignInAttempt, cancellationToken);
        var gameDay = gameDayClock.Current();
        var holder = await accessCodes.FindAsync(accessCode, gameDay.Date, cancellationToken);
        CharacterDocument? character = null;
        SignInCandidate? candidate = null;
        if (holder is not null)
        {
            await using var query = sessions.QuerySession();
            character = await query.LoadAsync<CharacterDocument>(holder.CharacterId, cancellationToken);
            candidate = character is null
                ? null
                : await SignInCandidates.LoadAsync(query, character, holder.EventId, gameDay.Date, cancellationToken);
        }

        if (NetworkSignInRules.Check(candidate, networkId) is { } refusal)
        {
            return NetworkSignInResult.Refused(refusal);
        }

        return await StartAsync(character!, holder!, networkId, deviceId, gameDay, cancellationToken);
    }

    private async Task<NetworkSignInResult> StartAsync(
        CharacterDocument character,
        AccessCodeHolder holder,
        Guid networkId,
        Guid deviceId,
        GameDay gameDay,
        CancellationToken cancellationToken)
    {
        var sessionId = Guid.NewGuid();
        var token = SecretTokens.CreateRandomToken();
        var started = new CharacterSessionStarted(sessionId, SecretTokens.HashSecret(token), character.Id, networkId,
            deviceId, holder.EventId, holder.Card.AccessCodeId, holder.Card.Version, gameDay.Date, gameDay.EndsAtUtc,
            timeProvider.GetUtcNow());

        // Sign-in is anonymous at the HTTP level; the session is attributed to the character the code was checked for.
        await using var session = sessions.OpenSession(character.Id.ToString("D"));
        session.Events.StartStream<CharacterSessionDocument>(sessionId, started);
        await session.SaveChangesAsync(cancellationToken);

        var document = new CharacterSessionDocument(sessionId, started.TokenHash, character.Id, networkId, deviceId,
            started.EventId, started.AccessCodeId, started.AccessCodeVersion, gameDay.Date, gameDay.EndsAtUtc);
        return new NetworkSignInResult(null, CharacterSessionService.ToSession(document, character), token);
    }
}
