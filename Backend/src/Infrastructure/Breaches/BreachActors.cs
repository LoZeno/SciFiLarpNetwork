using SciFiLarpNetwork.Backend.Application.Breaches;
using SciFiLarpNetwork.Backend.Application.HackingChallenges;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

internal static class BreachActors
{
    extension(ChallengeActor actor)
    {
        /// <summary>The breach the challenge is played in; <see langword="null"/> outside of one.</summary>
        public OpenBreach? Breach =>
            actor is { BreachId: { } breachId, NetworkId: { } networkId }
                ? new OpenBreach(breachId, actor.CharacterId, networkId)
                : null;
    }
}
