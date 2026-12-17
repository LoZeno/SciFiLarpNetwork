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
    IAccessCodeService accessCodes,
    ICharacterSessionService characterSessions,
    IGameDayClock gameDayClock,
    IPasswordHasher<object> passwordHasher,
    TimeProvider timeProvider) : INetworkSignInService
{
    private readonly object passwordSubject = new();

    /// <summary>
    /// Checked when nobody has the username, so that the time an answer takes does not tell which usernames exist.
    /// </summary>
    private readonly string unknownUserPasswordHash =
        passwordHasher.HashPassword(new object(), SecretTokens.CreateRandomToken());

    public Task<NetworkSignInResult> SignInWithAccessCodeAsync(
        Guid deviceId,
        Guid networkId,
        string accessCode,
        CancellationToken cancellationToken = default) =>
        SignInAsync(deviceId, networkId, gameDay => CheckAccessCodeAsync(accessCode, gameDay, cancellationToken),
            cancellationToken);

    public Task<NetworkSignInResult> SignInWithPasswordAsync(
        Guid deviceId,
        Guid networkId,
        string userName,
        string password,
        CancellationToken cancellationToken = default) =>
        SignInAsync(deviceId, networkId, gameDay => CheckPasswordAsync(userName, password, gameDay, cancellationToken),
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
        CharacterDocument? character = null;
        SignInCandidate? candidate = null;
        if (proof is not null)
        {
            await using var query = sessions.QuerySession();
            character = await query.LoadAsync<CharacterDocument>(proof.CharacterId, cancellationToken);
            candidate = character is null
                ? null
                : await SignInCandidates.LoadAsync(query, character, proof.EventId, gameDay.Date, cancellationToken);
        }

        if (NetworkSignInRules.Check(candidate, networkId) is { } refusal)
        {
            return NetworkSignInResult.Refused(refusal);
        }

        return await StartAsync(character!, proof!, networkId, deviceId, gameDay, cancellationToken);
    }

    private async Task<SignInProof?> CheckAccessCodeAsync(
        string accessCode,
        DateOnly gameDay,
        CancellationToken cancellationToken) =>
        await accessCodes.FindAsync(accessCode, gameDay, cancellationToken) is { } holder
            ? new SignInProof(holder.CharacterId, holder.EventId, holder.Card, CredentialsId: null)
            : null;

    private async Task<SignInProof?> CheckPasswordAsync(
        string userName,
        string password,
        DateOnly gameDay,
        CancellationToken cancellationToken)
    {
        if (!SignInCredentialRules.IsValidUserName(userName) || !SignInCredentialRules.IsValidPassword(password))
        {
            return null;
        }

        await using var query = sessions.QuerySession();
        var normalizedUserName = SignInCredentialRules.NormalizeUserName(userName);
        var secret = await query.Query<CharacterPasswordDocument>()
            .Where(document => document.NormalizedUserName == normalizedUserName)
            .FirstOrDefaultAsync(cancellationToken);
        var verification = passwordHasher.VerifyHashedPassword(
            passwordSubject, secret?.PasswordHash ?? unknownUserPasswordHash, password);
        if (secret is null || verification == PasswordVerificationResult.Failed)
        {
            return null;
        }

        var eventId = await SignInCandidates.FindRegisteredEventIdAsync(query, secret.Id, gameDay, cancellationToken);
        return new SignInProof(secret.Id, eventId, Card: null, secret.CredentialsId);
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
