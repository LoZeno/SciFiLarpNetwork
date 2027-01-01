using Marten;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Networks.NetworkDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn.CharacterSessionDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// Starts breaches through a bridge (SPEC-50). Each is a hacking session without a token, which belongs to the character session
/// of the hacker and ends with it. A character session has one at most, so opening another network leaves the first.
/// </summary>
internal sealed class RemoteBreachStarts(BreachStarts breaches, HackingSessionEnds ends, TimeProvider timeProvider)
{
    /// <summary>
    /// Appends the start to <paramref name="session"/>, which the caller saves. Nothing is appended when the character is no
    /// longer signed in.
    /// </summary>
    /// <param name="challengeId">The won challenge, or <see langword="null"/> when none was needed.</param>
    public async Task AppendAsync(IDocumentSession session, ChallengeActor actor, NetworkDocument network, Guid? challengeId,
        CancellationToken cancellationToken)
    {
        var stream = await session.Events.FetchForWriting<CharacterSessionDocument>(actor.CharacterSessionId, cancellationToken);
        if (stream.Aggregate is not { } signedIn)
        {
            return;
        }

        // One of the same network is ended with the breach that the new one replaces.
        if (await session.FindRemoteSessionAsync(signedIn.Id, cancellationToken) is { } earlier
            && earlier.NetworkId != network.Id)
        {
            await LeaveAsync(session, earlier, cancellationToken);
        }

        var now = timeProvider.GetUtcNow();
        var started = new HackingSessionStarted(Guid.NewGuid(), TokenHash: null, signedIn.CharacterId, network.Id,
            signedIn.DeviceId, signedIn.EventId, AccessCodeId: null, AccessCodeVersion: null, CredentialsId: null,
            signedIn.GameDay, signedIn.ExpiresAtUtc, now)
        {
            CharacterSessionId = signedIn.Id
        };
        var breach = await breaches.AppendAsync(session, HackingSessionProjection.ToDocument(started), network, challengeId,
                         cancellationToken)
                     ?? throw new InvalidOperationException("A new hacking session cannot have an open breach.");
        session.Events.StartStream<HackingSessionDocument>(started.SessionId, started,
            new HackingSessionBreached(started.SessionId, breach.BreachId, now));
        session.Store(new HackingContactDocument(started.SessionId, now));
        stream.AppendOne(new RemoteBreachOpened(signedIn.Id, started.SessionId, network.Id, now));
    }

    private async Task LeaveAsync(IDocumentSession session, HackingSessionDocument earlier, CancellationToken cancellationToken)
    {
        var stream = await session.Events.FetchForWriting<HackingSessionDocument>(earlier.Id, cancellationToken);
        var breach = await session.Events.FetchForWriting<BreachDocument>(
            BreachRules.StreamId(earlier.CharacterId, earlier.NetworkId), cancellationToken);
        await ends.AppendEndAsync(session, stream, breach, HackingSessionEndReason.Left, refusal: null, cancellationToken);
    }
}
