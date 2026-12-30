using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Application.Encryption;
using SciFiLarpNetwork.Backend.Domain.Events.EncryptionEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Encryption.EncryptionDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.Encryption;

public partial class EncryptionRequestProjection : SingleStreamProjection<EncryptionRequestDocument, Guid>
{
    public EncryptionRequestProjection()
    {
        IncludeType<EncryptionRequested>();
        IncludeType<EncryptionRequestOpened>();
        IncludeType<EncryptionRequestApproved>();
        IncludeType<EncryptionRequestUsed>();
        IncludeType<EncryptionRequestCancelled>();
    }

    public override EncryptionRequestDocument? Evolve(EncryptionRequestDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            EncryptionRequested requested => new EncryptionRequestDocument(
                requested.EncryptionRequestId,
                requested.Code,
                requested.OwnerCharacterId,
                requested.NetworkId,
                requested.OwnerSessionId,
                requested.ItemKind,
                requested.ItemId,
                requested.InboxId,
                requested.DestinationFolderId,
                EncryptionRequestState.Open,
                HelperCharacterId: null,
                Level: null,
                requested.ExpiresAtUtc),
            EncryptionRequestOpened opened when snapshot is not null => snapshot with
            {
                Openings = new Dictionary<Guid, StoredEncryptionOpening>(snapshot.Openings)
                {
                    [opened.HelperCharacterId] = new StoredEncryptionOpening(
                        opened.Game,
                        snapshot.Openings.GetValueOrDefault(opened.HelperCharacterId)?.OpenedAtUtc ?? opened.OccurredAtUtc,
                        opened.Lifetime)
                },
                ExpiresAtUtc = opened.ExpiresAtUtc
            },
            EncryptionRequestApproved approved when snapshot is not null => snapshot with
            {
                State = EncryptionRequestState.Approved,
                HelperCharacterId = approved.HelperCharacterId,
                Level = approved.Level,
                ExpiresAtUtc = approved.ExpiresAtUtc
            },
            EncryptionRequestUsed when snapshot is not null => snapshot with { State = EncryptionRequestState.Used },
            EncryptionRequestCancelled when snapshot is not null =>
                snapshot with { State = EncryptionRequestState.Cancelled },
            _ => snapshot
        };
}
