using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Domain.BreachAlerts;

/// <summary>
/// All that a hacker did in a network on one game day, from their first breach of the day to the end of the breach an alert is
/// about.
/// </summary>
/// <param name="BreachIds">The breaches of the span.</param>
/// <param name="OpeningChallengeIds">The won challenges that opened the network, which ran before their breach did.</param>
/// <param name="HackerLevel">The hacker's highest hacking level in the span.</param>
/// <param name="Acts">What the hacker did, oldest first.</param>
public sealed record TrackedSpan(
    IReadOnlySet<Guid> BreachIds,
    IReadOnlySet<Guid> OpeningChallengeIds,
    int HackerLevel,
    IReadOnlyList<HackedAct> Acts)
{
    /// <param name="breachEvents">The events of all the hacker's breaches of the network, oldest first.</param>
    /// <param name="alertedBreachId">The breach the alert is about, the last one of the span.</param>
    public static TrackedSpan Of(IReadOnlyCollection<object> breachEvents, DateOnly gameDay, Guid alertedBreachId)
    {
        var breaches = new List<BreachStarted>();
        foreach (var started in breachEvents.OfType<BreachStarted>().Where(started => started.Watch?.GameDay == gameDay))
        {
            breaches.Add(started);
            if (started.BreachId == alertedBreachId)
            {
                break;
            }
        }

        var breachIds = breaches.Select(started => started.BreachId).ToHashSet();
        return new TrackedSpan(
            breachIds,
            breaches.Select(started => started.ChallengeId).OfType<Guid>().ToHashSet(),
            breaches.Select(started => started.Watch!.HackerLevel).DefaultIfEmpty(1).Max(),
            [
                .. breachEvents.Select(ActOf).OfType<(Guid BreachId, HackedAct Act)>()
                    .Where(done => breachIds.Contains(done.BreachId))
                    .Select(done => done.Act)
            ]);
    }

    private static (Guid BreachId, HackedAct Act)? ActOf(object breachEvent) =>
        breachEvent switch
        {
            BreachNodeOpened opened => (opened.BreachId, new HackedAct(
                new HackedThing(opened.Kind.Target, opened.NodeId, null, opened.Label, opened.TargetName),
                HackedAction.Opened, opened.OccurredAtUtc)),
            BreachItemOpened opened => (opened.BreachId,
                new HackedAct(ThingOf(opened.Item), HackedAction.Opened, opened.OccurredAtUtc)),
            BreachItemOpenedAgain opened => (opened.BreachId,
                new HackedAct(ThingOf(opened.Item), HackedAction.Opened, opened.OccurredAtUtc)),
            BreachItemCopied copied => (copied.BreachId, new HackedAct(ThingOf(copied.Item),
                copied.AttachmentTitle is null ? HackedAction.Copied : HackedAction.AttachmentCopied, copied.OccurredAtUtc)),
            BreachStoryChanged changed => (changed.BreachId, new HackedAct(
                new HackedThing(HackingTarget.NewsStory, changed.StoryId, null, changed.Title, changed.Title),
                HackedAction.Changed, changed.OccurredAtUtc)),
            _ => null
        };

    private static HackedThing ThingOf(BreachedItem item) =>
        new(item.Target, item.ItemId, item.NodeLabel, item.Name, item.TargetName);
}
