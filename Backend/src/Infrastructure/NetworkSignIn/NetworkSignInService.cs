using Marten;
using Microsoft.AspNetCore.Identity;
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
    SignInProofs proofs,
    ICharacterSessionService characterSessions,
    IGameDayClock gameDayClock,
    TimeProvider timeProvider) : INetworkSignInService
{
    public Task<NetworkSignInResult> SignInWithAccessCodeAsync(
        Guid deviceId,
        Guid networkId,
        string accessCode,
        CancellationToken cancellationToken = default) =>
        SignInAsync(deviceId, networkId, gameDay => proofs.CheckAccessCodeAsync(accessCode, gameDay, cancellationToken),
            cancellationToken);

    public Task<NetworkSignInResult> SignInWithPasswordAsync(
        Guid deviceId,
        Guid networkId,
        string userName,
        string password,
        CancellationToken cancellationToken = default) =>
        SignInAsync(deviceId, networkId, gameDay => proofs.CheckPasswordAsync(userName, password, gameDay, cancellationToken),
            cancellationToken);

    private async Task<NetworkSignInResult> SignInAsync(
        Guid deviceId,
        Guid networkId,
        Func<DateOnly, Task<SignInProof?>> check,
        CancellationToken cancellationToken)
    {
        await characterSessions.EndDeviceSessionsAsync(deviceId, CharacterSessionEndReason.SignInAttempt, cancellationToken);
        var gameDay = gameDayClock.Current();
        var proof = await check(gameDay.Date);
        var (character, refusal) = await proofs.FindCharacterAsync(proof, networkId, gameDay.Date, cancellationToken);
        return refusal is { } reason
            ? NetworkSignInResult.Refused(reason)
            : await StartAsync(character!, proof!, networkId, deviceId, gameDay, cancellationToken);
    }

    private async Task<NetworkSignInResult> StartAsync(
        CharacterDocument character,
        SignInProof proof,
        Guid networkId,
        Guid deviceId,
        GameDay gameDay,
        CancellationToken cancellationToken)
    {
        var sessionId = Guid.NewGuid();
        var token = SecretTokens.CreateRandomToken();
        var started = new CharacterSessionStarted(sessionId, SecretTokens.HashSecret(token), character.Id, networkId,
            deviceId, proof.EventId!.Value, proof.Card?.AccessCodeId, proof.Card?.Version, proof.CredentialsId,
            gameDay.Date, gameDay.EndsAtUtc, timeProvider.GetUtcNow());

        // Sign-in is anonymous at the HTTP level; the session is attributed to the character that was just checked.
        await using var session = sessions.OpenSession(character.Id.ToString("D"));
        session.Events.StartStream<CharacterSessionDocument>(sessionId, started);
        await session.SaveChangesAsync(cancellationToken);

        return new NetworkSignInResult(null,
            CharacterSessionService.ToSession(CharacterSessionProjection.ToDocument(started), character), token);
    }
}
