using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Domain.Events.HackingPlugEvents;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs.HackingPlugDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Secrets;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingPlugs;

internal sealed class HackingPlugUses(TimeProvider timeProvider) : IHackingPlugUses
{
    public async Task<PlugApplication> ApplyAsync(IDocumentSession session, string? code, PlugChallenge challenge,
        CancellationToken cancellationToken = default)
    {
        if (challenge.HackingLevel is not { } hackingLevel)
        {
            return Refused(PlugUseRefusal.HackingNotAllowed);
        }

        if (!PlugUseRules.AcceptsPlugs(challenge.Target))
        {
            return Refused(PlugUseRefusal.TargetTakesNoPlug);
        }

        if (await FetchByCodeAsync(session, code, cancellationToken) is not { Aggregate: { } plug } stream)
        {
            return Refused(PlugUseRefusal.UnknownPlug);
        }

        if (PlugUseRules.Refusal(plug.Power, plug.IsArchived, plug.RemainingUses, challenge.Difficulty) is { } refusal)
        {
            return Refused(refusal);
        }

        stream.AppendOne(new HackingPlugUsed(plug.Id, challenge.ChallengeId, challenge.CharacterId, challenge.Target,
            plug.Power, timeProvider.GetUtcNow(), hackingLevel, challenge.BreachId));
        return new PlugApplication(
            new AppliedPlug(plug.Id, plug.Name, plug.Power, plug.Power.EffectiveLevel(hackingLevel)), null);
    }

    private static PlugApplication Refused(PlugUseRefusal refusal) => new(null, refusal);

    private static async Task<IEventStream<HackingPlugDocument>?> FetchByCodeAsync(IDocumentSession session, string? code,
        CancellationToken cancellationToken)
    {
        if (PlugCodeText.Text.Normalize(code) is not { } normalizedCode)
        {
            return null;
        }

        var hash = SecretTokens.HashSecret(normalizedCode);
        var plugId = await FindPlugIdAsync(session, hash, cancellationToken);
        if (plugId == Guid.Empty)
        {
            return null;
        }

        // Printing the card gives a new code and moves the stream on, so a code still current after this fetch stays so until the save.
        var stream = await session.Events.FetchForWriting<HackingPlugDocument>(plugId, cancellationToken);
        return await FindPlugIdAsync(session, hash, cancellationToken) == plugId ? stream : null;
    }

    /// <returns><see cref="Guid.Empty"/> when no plug has the code now.</returns>
    private static Task<Guid> FindPlugIdAsync(IQuerySession session, string hash, CancellationToken cancellationToken) =>
        session.Query<HackingPlugSecretDocument>()
            .Where(secret => secret.CodeHash == hash)
            .Select(secret => secret.Id)
            .FirstOrDefaultAsync(cancellationToken);
}
