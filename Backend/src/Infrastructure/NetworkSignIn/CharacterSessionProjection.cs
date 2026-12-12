using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.CharacterSessionEvents;
using SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn.CharacterSessionDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;

public partial class CharacterSessionProjection : SingleStreamProjection<CharacterSessionDocument, Guid>
{
    public CharacterSessionProjection()
    {
        IncludeType<CharacterSessionStarted>();
        IncludeType<CharacterSessionEnded>();
    }

    public override CharacterSessionDocument? Evolve(CharacterSessionDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            CharacterSessionStarted started => new CharacterSessionDocument(started.SessionId, started.TokenHash,
                started.CharacterId, started.NetworkId, started.DeviceId, started.EventId, started.AccessCodeId,
                started.AccessCodeVersion, started.GameDay, started.ExpiresAtUtc),
            CharacterSessionEnded => null,
            _ => snapshot
        };
}
