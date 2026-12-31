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
        IncludeType<RemoteBreachOpened>();
        IncludeType<CharacterSessionEnded>();
    }

    public override CharacterSessionDocument? Evolve(CharacterSessionDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            CharacterSessionStarted started => ToDocument(started),
            CharacterSessionEnded => null,
            _ => snapshot
        };

    internal static CharacterSessionDocument ToDocument(CharacterSessionStarted started) =>
        new(started.SessionId, started.TokenHash, started.CharacterId, started.NetworkId, started.DeviceId,
            started.EventId, started.AccessCodeId, started.AccessCodeVersion, started.CredentialsId, started.GameDay,
            started.ExpiresAtUtc);
}
