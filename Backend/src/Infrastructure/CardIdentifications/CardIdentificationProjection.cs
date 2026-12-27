using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.CardIdentifications;
using SciFiLarpNetwork.Backend.Domain.Events.CardIdentificationEvents;
using SciFiLarpNetwork.Backend.Domain.StartLimits;
using SciFiLarpNetwork.Backend.Infrastructure.CardIdentifications.CardIdentificationDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.CardIdentifications;

public partial class CardIdentificationProjection : SingleStreamProjection<CardIdentificationDocument, Guid>
{
    public CardIdentificationProjection()
    {
        IncludeType<CardIdentificationStarted>();
        IncludeType<CardIdentificationStopped>();
    }

    public override CardIdentificationDocument? Evolve(CardIdentificationDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            CardIdentificationStarted started => new CardIdentificationDocument(
                id,
                started.IdentificationId,
                started.CharacterSessionId,
                started.CardKind,
                started.Card,
                started.OccurredAtUtc,
                started.OccurredAtUtc.AddSeconds(started.WaitSeconds),
                IsStopped: false,
                CharacterStartLimit.Append(
                    snapshot?.RecentStarts ?? [], started.OccurredAtUtc, CardIdentificationRules.MaximumStarts)),
            CardIdentificationStopped stopped when snapshot is not null
                                                   && snapshot.IdentificationId == stopped.IdentificationId =>
                snapshot with { IsStopped = true },
            _ => snapshot
        };
}
