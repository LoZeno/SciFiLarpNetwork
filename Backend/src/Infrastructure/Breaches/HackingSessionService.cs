using Marten;
using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;
using SciFiLarpNetwork.Backend.Infrastructure.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

internal sealed class HackingSessionService(
    AttributedSessionFactory sessions,
    SignInProofs proofs,
    ICharacterSessionService characterSessions,
    ICharacterGameFlagService gameFlags,
    HackingSessionEnds ends,
    BreachStarts breaches,
    HackingContacts contacts,
    HackingChallengeEnds challenges,
    IGameDayClock gameDayClock,
    TimeProvider timeProvider) : IHackingSessionService
{
    /// <summary>Longer than any token the server issues; longer input is not hashed.</summary>
    private const int MaximumTokenLength = 128;

    public Task<HackingAccessResult> StartWithAccessCodeAsync(Guid deviceId, Guid networkId, string accessCode,
        CancellationToken cancellationToken = default) =>
        StartAsync(deviceId, networkId, requiredNetworkId: null,
            gameDay => proofs.CheckAccessCodeAsync(accessCode, gameDay, cancellationToken), cancellationToken);

    public Task<HackingAccessResult> StartWithPasswordAsync(Guid deviceId, Guid networkId, string userName, string password,
        CancellationToken cancellationToken = default) =>
        StartAsync(deviceId, networkId, requiredNetworkId: networkId,
            gameDay => proofs.CheckPasswordAsync(userName, password, gameDay, cancellationToken), cancellationToken);

    public async Task<HackingSession?> FindAsync(string? token, Guid deviceId, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(token) || token.Length > MaximumTokenLength)
        {
            return null;
        }

        await using var query = sessions.QuerySession();
        var hash = SecretTokens.HashSecret(token);
        var hacking = await query.Query<HackingSessionDocument>()
            .Where(document => document.TokenHash == hash)
            .FirstOrDefaultAsync(cancellationToken);
        if (hacking is null || hacking.DeviceId != deviceId)
        {
            return null;
        }

        var character = await query.LoadAsync<CharacterDocument>(hacking.CharacterId, cancellationToken);
        if (await FindEndAsync(query, hacking, character, cancellationToken) is var (reason, loss))
        {
            await ends.EndAsync(hacking, reason, loss?.Refusal, cancellationToken);
            return null;
        }

        await contacts.RecordAsync(hacking, cancellationToken);
        return ToSession(hacking, character!, await FindBreachIdAsync(query, hacking, cancellationToken));
    }

    public async Task<RemoteBreach?> FindRemoteAsync(Guid characterSessionId, bool isContact,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        if (await query.FindRemoteSessionAsync(characterSessionId, cancellationToken) is not { } hacking)
        {
            return null;
        }

        var ownEnd = hacking.OwnEnd(await query.LoadAsync<HackingContactDocument>(hacking.Id, cancellationToken));
        var network = await query.LoadAsync<NetworkDocument>(hacking.NetworkId, cancellationToken);
        if (ownEnd.AtUtc <= timeProvider.GetUtcNow() || network is not { IsEnabled: true })
        {
            await ends.EndAsync(hacking, HackingSessionEndReason.NetworkClosed, refusal: null, cancellationToken);
            return null;
        }

        if (isContact)
        {
            await contacts.RecordAsync(hacking, cancellationToken);
        }

        var character = await query.LoadAsync<CharacterDocument>(hacking.CharacterId, cancellationToken);
        return await FindBreachIdAsync(query, hacking, cancellationToken) is { } breachId
            ? new RemoteBreach(ToSession(hacking, character!, breachId), network.ToSummary())
            : null;
    }

    public Task LeaveRemoteAsync(Guid characterSessionId, CancellationToken cancellationToken = default) =>
        ends.EndRemoteAsync(characterSessionId, HackingSessionEndReason.Left, refusal: null, cancellationToken);

    private async Task<(HackingSessionEndReason Reason, SignInLoss? Loss)?> FindEndAsync(IQuerySession query,
        HackingSessionDocument hacking, CharacterDocument? character, CancellationToken cancellationToken)
    {
        var ownEnd = hacking.OwnEnd(await query.LoadAsync<HackingContactDocument>(hacking.Id, cancellationToken));
        if (ownEnd.AtUtc <= timeProvider.GetUtcNow())
        {
            return (ownEnd.Reason, null);
        }

        var basis = new SignInBasis(hacking.CharacterId, hacking.CredentialsId is null ? null : hacking.NetworkId,
            hacking.EventId, hacking.GameDay, hacking.AccessCodeId, hacking.AccessCodeVersion, hacking.CredentialsId);
        return await query.FindSignInLossAsync(basis, character, cancellationToken) is { } loss
            ? (ReasonOf(loss.Kind), loss)
            : null;
    }

    private static HackingSessionEndReason ReasonOf(SignInLossKind loss) =>
        loss switch
        {
            SignInLossKind.CardPrintedAgain => HackingSessionEndReason.CardPrintedAgain,
            SignInLossKind.CredentialsChanged => HackingSessionEndReason.CredentialsChanged,
            _ => HackingSessionEndReason.Refused
        };

    private async Task<HackingAccessResult> StartAsync(Guid deviceId, Guid networkId, Guid? requiredNetworkId,
        Func<DateOnly, Task<SignInProof?>> check, CancellationToken cancellationToken)
    {
        await characterSessions.EndDeviceSessionsAsync(deviceId, CharacterSessionEndReason.SignInAttempt, cancellationToken);
        var gameDay = gameDayClock.Current();
        var proof = await check(gameDay.Date);
        var (character, refusal) =
            await proofs.FindCharacterAsync(proof, requiredNetworkId, gameDay.Date, cancellationToken);
        if (refusal is not null
            || await gameFlags.GetLevelWithAccessAsync(character!.Id, GameFlag.ImprovesHacking, cancellationToken) is null)
        {
            return new HackingAccessResult(refusal, null, null);
        }

        return await LostRaces.RetriedAsync(() =>
            StartAsync(character, proof!, deviceId, networkId, gameDay, cancellationToken));
    }

    private async Task<HackingAccessResult> StartAsync(CharacterDocument character, SignInProof proof, Guid deviceId,
        Guid networkId, GameDay gameDay, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var token = SecretTokens.CreateRandomToken();
        var started = new HackingSessionStarted(Guid.NewGuid(), SecretTokens.HashSecret(token), character.Id, networkId,
            deviceId, proof.EventId!.Value, proof.Card?.AccessCodeId, proof.Card?.Version, proof.CredentialsId,
            gameDay.Date, gameDay.EndsAtUtc, now);
        var hacking = HackingSessionProjection.ToDocument(started);

        // The hacking access is anonymous at the HTTP level; the session is attributed to the character just checked.
        await using var session = sessions.OpenSession(character.Id.ToString("D"));
        session.Events.StartStream<HackingSessionDocument>(started.SessionId, started);
        session.Store(new HackingContactDocument(started.SessionId, now));
        var network = await session.LoadAsync<NetworkDocument>(networkId, cancellationToken)
                      ?? throw new InvalidOperationException("The device check only opens networks that exist.");
        if (network.ProtectionLevel == 0)
        {
            await breaches.AppendAsync(session, hacking, network, challengeId: null, cancellationToken);
        }

        await session.SaveChangesAsync(cancellationToken);

        // The new breach may have ended an earlier one with a challenge still running in it.
        await challenges.EndIfOverAsync(character.Id, cancellationToken);
        await using var query = sessions.QuerySession();
        return new HackingAccessResult(null,
            ToSession(hacking, character, await FindBreachIdAsync(query, hacking, cancellationToken)), token);
    }

    private static async Task<Guid?> FindBreachIdAsync(IQuerySession query, HackingSessionDocument hacking,
        CancellationToken cancellationToken)
    {
        var breach = await query.LoadAsync<BreachDocument>(
            BreachRules.StreamId(hacking.CharacterId, hacking.NetworkId), cancellationToken);
        return breach.IsOpenIn(hacking.Id) ? breach.BreachId : null;
    }

    private static HackingSession ToSession(HackingSessionDocument hacking, CharacterDocument character, Guid? breachId) =>
        new(hacking.Id, character.Id, character.Name, hacking.NetworkId, hacking.DeviceId, hacking.ExpiresAtUtc, breachId)
        {
            IsRemote = hacking.CharacterSessionId is not null
        };
}
