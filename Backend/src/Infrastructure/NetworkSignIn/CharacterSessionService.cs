using Marten;
using Microsoft.Extensions.Logging;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;
using SciFiLarpNetwork.Backend.Infrastructure.AccessCards.AccessCardDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn.CharacterSessionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;

internal sealed partial class CharacterSessionService(
    AttributedSessionFactory sessions,
    HackingChallengeEnds hackingChallenges,
    HackingSessionEnds hackingSessions,
    TimeProvider timeProvider,
    ILogger<CharacterSessionService> logger) : ICharacterSessionService
{
    /// <summary>Longer than any token the server issues; longer input is not hashed.</summary>
    private const int MaximumTokenLength = 128;

    public async Task<CharacterSession?> FindAsync(
        string? token,
        Guid deviceId,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > MaximumTokenLength)
        {
            return null;
        }

        await using var query = sessions.QuerySession();
        var hash = SecretTokens.HashSecret(token);
        var session = await query.Query<CharacterSessionDocument>()
            .Where(document => document.TokenHash == hash)
            .FirstOrDefaultAsync(cancellationToken);
        if (session is null || session.DeviceId != deviceId)
        {
            return null;
        }

        var character = await query.LoadAsync<CharacterDocument>(session.CharacterId, cancellationToken);
        if (await EndCauseAsync(query, session, character, cancellationToken) is { } cause)
        {
            // Ended for good, so undoing the change that refused it does not bring the session back.
            await EndAsync(session, cause.Reason, cause.Refusal, cancellationToken);
            return null;
        }

        return ToSession(session, character!);
    }

    /// <returns>Why the session can no longer be used, or <see langword="null"/> when it has not expired, the card
    /// or credentials it was opened with are still the current ones, and the sign-in rules still let the character in.</returns>
    private async Task<(CharacterSessionEndReason Reason, SignInRefusal? Refusal)?> EndCauseAsync(
        IQuerySession query,
        CharacterSessionDocument session,
        CharacterDocument? character,
        CancellationToken cancellationToken)
    {
        if (session.ExpiresAtUtc <= timeProvider.GetUtcNow())
        {
            return (CharacterSessionEndReason.Expired, null);
        }

        var basis = new SignInBasis(session.CharacterId, session.NetworkId, session.EventId, session.GameDay,
            session.AccessCodeId, session.AccessCodeVersion, session.CredentialsId);
        return await query.FindSignInLossAsync(basis, character, cancellationToken) switch
        {
            null => null,
            { Kind: SignInLossKind.CardPrintedAgain } => (CharacterSessionEndReason.CardPrintedAgain, null),
            { Kind: SignInLossKind.CredentialsChanged } => (CharacterSessionEndReason.CredentialsChanged, null),
            { Refusal: var refusal } => (CharacterSessionEndReason.Refused, refusal)
        };
    }

    public async Task EndDeviceSessionsAsync(
        Guid deviceId,
        CharacterSessionEndReason reason,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<CharacterSessionDocument> deviceSessions;
        await using (var query = sessions.QuerySession())
        {
            deviceSessions = await query.Query<CharacterSessionDocument>()
                .Where(document => document.DeviceId == deviceId)
                .ToListAsync(cancellationToken);
        }

        foreach (var deviceSession in deviceSessions)
        {
            await EndAsync(deviceSession, reason, null, cancellationToken);
        }

        await hackingSessions.EndDeviceSessionsAsync(deviceId, HackingReason(reason), cancellationToken);
    }

    private static HackingSessionEndReason HackingReason(CharacterSessionEndReason reason) =>
        reason switch
        {
            CharacterSessionEndReason.SignedOut => HackingSessionEndReason.Left,
            CharacterSessionEndReason.SignInAttempt => HackingSessionEndReason.DeviceTakenOver,
            CharacterSessionEndReason.NetworkClosed => HackingSessionEndReason.NetworkClosed,
            CharacterSessionEndReason.DeviceUnregistered => HackingSessionEndReason.DeviceUnregistered,
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, "This reason ends one session, not a device's.")
        };

    public static CharacterSession ToSession(CharacterSessionDocument session, CharacterDocument character) =>
        new(session.Id, character.Id, character.Title, character.Name, session.NetworkId, session.GameDay,
            session.ExpiresAtUtc);

    /// <summary>
    /// The end is attributed to the request's actor when there is one, such as an administrator unregistering the
    /// device; otherwise, for the device itself and the server's session check, to the session's own character.
    /// </summary>
    private async Task EndAsync(
        CharacterSessionDocument deviceSession,
        CharacterSessionEndReason reason,
        SignInRefusal? refusal,
        CancellationToken cancellationToken)
    {
        await using var session = sessions.OpenSession(deviceSession.CharacterId.ToString("D"));
        var stream = await session.Events.FetchForWriting<CharacterSessionDocument>(deviceSession.Id, cancellationToken);
        if (stream.Aggregate is null)
        {
            return;
        }

        stream.AppendOne(new CharacterSessionEnded(deviceSession.Id, reason, refusal, timeProvider.GetUtcNow()));

        // A concurrent end of the same session already achieved the same outcome, and logged it.
        if (await session.TrySaveChangesAsync(cancellationToken) &&
            reason is not (CharacterSessionEndReason.SignedOut or CharacterSessionEndReason.SignInAttempt))
        {
            LogEndedByServer(deviceSession.Id, deviceSession.CharacterId, deviceSession.DeviceId,
                refusal is null ? reason.ToString() : $"{reason} ({refusal})");
        }

        await hackingChallenges.EndIfOverAsync(deviceSession.CharacterId, cancellationToken);
    }

    /// <summary>Never logs the token.</summary>
    [LoggerMessage(
        Level = LogLevel.Information,
        Message = "Ended character session {SessionId} of character {CharacterId} on device {DeviceId}: {Reason}.")]
    private partial void LogEndedByServer(Guid sessionId, Guid characterId, Guid deviceId, string reason);
}
