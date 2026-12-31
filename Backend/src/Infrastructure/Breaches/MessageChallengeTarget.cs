using Marten;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// The messages of the inboxes that are open in a breach. A success opens the message for the rest of that breach, only in
/// the view and inbox where it was played; a failure makes the hacker wait for it everywhere.
/// </summary>
internal sealed class MessageChallengeTarget(
    BreachMessageReader messages,
    BreachMessageParties parties,
    BreachItemOpenings openings) : IChallengeTarget
{
    public HackingTarget Kind => HackingTarget.Message;

    public async Task<ChallengeTargetState?> FindAsync(IDocumentSession session, ChallengeActor actor, Guid targetId,
        CancellationToken cancellationToken) =>
        actor.Breach is { } breach
        && await messages.FindAsync(session, breach, targetId, cancellationToken) is { } message
            ? new ChallengeTargetState((await parties.DescribeAsync(session, message, cancellationToken)).TargetName,
                message.IsOpen ? 0 : message.Level, Version: message.InboxVersion, CooldownId: message.Message.Id)
            : null;

    public async Task OpenAsync(IDocumentSession session, ChallengeActor actor, Guid targetId, ChallengeTargetState state,
        WonChallenge? won, CancellationToken cancellationToken)
    {
        if (won is { ChallengeId: var wonChallengeId }
            && state.Level > 0
            && actor.Breach is { } breach
            && await messages.FindAsync(session, breach, targetId, cancellationToken) is { } message)
        {
            // The level that was beaten, so that a message hidden or raised since the state was read stays locked.
            var item = await parties.DescribeAsync(session, message, cancellationToken) with { Level = state.Level };
            await openings.TryAppendHackedAsync(session, breach, item, state.Version, wonChallengeId, cancellationToken);
        }
    }
}
