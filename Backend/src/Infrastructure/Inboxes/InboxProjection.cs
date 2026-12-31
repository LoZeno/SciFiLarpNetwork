using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.InboxEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Inboxes.InboxDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Inboxes;

public partial class InboxProjection : SingleStreamProjection<InboxDocument, Guid>
{
    public InboxProjection()
    {
        IncludeType<InboxOpened>();
        IncludeType<InboxClosed>();
        IncludeType<InboxReopened>();
        IncludeType<InboxRenamed>();
        IncludeType<InboxProtectionLevelChanged>();
    }

    public override InboxDocument? Evolve(InboxDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            InboxOpened opened => new InboxDocument(
                opened.InboxId,
                opened.CharacterId,
                opened.NetworkId,
                opened.Name,
                InboxDocument.NetworkNameKey(opened.NetworkId, opened.Name),
                IsOpen: true)
            {
                LevelSteps = [new InboxLevelStep(e.Version, 0, opened.OccurredAtUtc)]
            },
            InboxClosed when snapshot is not null => snapshot with { IsOpen = false },
            InboxReopened when snapshot is not null => snapshot with { IsOpen = true },
            InboxRenamed renamed when snapshot is not null => snapshot with
            {
                Name = renamed.Name,
                NetworkName = InboxDocument.NetworkNameKey(snapshot.NetworkId, renamed.Name)
            },
            InboxProtectionLevelChanged changed when snapshot is not null => snapshot with
            {
                ProtectionLevel = changed.Level,
                LevelVersion = e.Version,
                LevelRaisedVersion = changed.Level > snapshot.ProtectionLevel ? e.Version : snapshot.LevelRaisedVersion,
                LevelSteps = [.. snapshot.AllLevels(), new InboxLevelStep(e.Version, changed.Level, changed.OccurredAtUtc)]
            },
            _ => snapshot
        };
}
