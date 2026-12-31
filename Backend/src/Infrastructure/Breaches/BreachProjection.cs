using JasperFx.Events;
using Marten.Events.Aggregation;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Infrastructure.Breaches.BreachDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Datapads;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

public partial class BreachProjection : SingleStreamProjection<BreachDocument, Guid>
{
    public BreachProjection()
    {
        IncludeType<BreachStarted>();
        IncludeType<BreachEnded>();
        IncludeType<BreachDatapadChosen>();
        IncludeType<BreachNodeOpened>();
        IncludeType<BreachItemOpened>();
        IncludeType<BreachFileDecoded>();
        IncludeType<BreachStoryOpened>();
        IncludeType<BreachPlantingWon>();
        IncludeType<BreachStoryPlanted>();
    }

    public override BreachDocument? Evolve(BreachDocument? snapshot, Guid id, IEvent e) =>
        e.Data switch
        {
            BreachStarted started => new BreachDocument(id, started.BreachId, started.CharacterId, started.NetworkId,
                started.NetworkName, started.DeviceId, started.SessionId, started.OccurredAtUtc)
            {
                Watch = started.Watch
            },
            BreachEnded ended when snapshot is not null => snapshot with { EndedAtUtc = ended.OccurredAtUtc },
            BreachDatapadChosen chosen when snapshot is not null => snapshot with
            {
                CopyDatapad = new DatapadKey(chosen.DatapadId, chosen.AccessCode, chosen.CopyId)
            },
            BreachNodeOpened opened when snapshot is not null => snapshot with
            {
                OpenedNodes =
                [
                    .. snapshot.OpenedNodes,
                    new OpenedBreachNode(opened.NodeId, opened.LevelRaisedVersion, opened.Version)
                ]
            },
            BreachItemOpened opened when snapshot is not null => snapshot with
            {
                OpenedItems =
                [
                    .. snapshot.OpenedItems,
                    new OpenedBreachItem(opened.Item.ItemId, opened.NodeVersion,
                        IsHacked: opened.ChallengeId is not null, opened.Item.Level)
                ]
            },
            BreachFileDecoded decoded when snapshot is not null => snapshot with
            {
                DecodedItemIds = [.. snapshot.DecodedItemIds, decoded.FileId]
            },
            BreachStoryOpened opened when snapshot is not null => snapshot with
            {
                OpenedStories = [.. snapshot.OpenedStories, new OpenedBreachStory(opened.StoryId, opened.Level)]
            },
            BreachPlantingWon won when snapshot is not null => snapshot with
            {
                Planting = new WonPlanting(won.ChallengeId, won.Difficulty, won.HackerLevel)
            },
            BreachStoryPlanted when snapshot is not null => snapshot with { Planting = null },
            _ => snapshot
        };
}
