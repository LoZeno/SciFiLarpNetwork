using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

public partial class HackingSessionProjection : SingleStreamProjection<HackingSessionDocument, Guid>
{
    public HackingSessionProjection()
    {
        IncludeType<HackingSessionStarted>();
        IncludeType<HackingSessionBreached>();
        IncludeType<HackingSessionEnded>();
    }

    public override HackingSessionDocument? Evolve(HackingSessionDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            HackingSessionStarted started => ToDocument(started),
            HackingSessionEnded => null,
            _ => snapshot
        };

    internal static HackingSessionDocument ToDocument(HackingSessionStarted started) =>
        new(started.SessionId, started.TokenHash, started.CharacterId, started.NetworkId, started.DeviceId,
            started.EventId, started.AccessCodeId, started.AccessCodeVersion, started.CredentialsId, started.GameDay,
            started.ExpiresAtUtc)
        {
            CharacterSessionId = started.CharacterSessionId
        };
}
