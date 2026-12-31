namespace SciFiLarpNetwork.Backend.Domain.BreachAlerts;

/// <summary>What a won tracking challenge finds among the things a hacker did.</summary>
public static class HackedActs
{
    /// <param name="acts">What the hacker did in the tracked span, oldest first.</param>
    /// <param name="found">What any defender found before about the same hacker's game day in the network.</param>
    /// <returns>
    /// The thing the hacker did something with last, among those that were never found or to which they did something new
    /// since; <see langword="null"/> when nothing is left.
    /// </returns>
    public static HackedThingFinding? FindNewest(IReadOnlyList<HackedAct> acts, IReadOnlyCollection<HackedThingFinding> found) =>
        acts.Reverse()
            .GroupBy(act => (act.Thing.Target, act.Thing.ItemId))
            .Select(ToFinding)
            .FirstOrDefault(finding => !IsKnown(finding, found));

    /// <param name="newestFirst">Everything done to one thing, newest first.</param>
    private static HackedThingFinding ToFinding(IEnumerable<HackedAct> newestFirst)
    {
        HackedAct[] acts = [.. newestFirst];
        return new HackedThingFinding(acts[0].Thing,
            [.. acts.DistinctBy(act => act.Action).Reverse().Select(act => new HackedThingAction(act.Action, act.OccurredAtUtc))]);
    }

    private static bool IsKnown(HackedThingFinding finding, IEnumerable<HackedThingFinding> found)
    {
        var knownActions = found
            .Where(earlier => earlier.Thing.IsSameAs(finding.Thing))
            .SelectMany(earlier => earlier.Actions)
            .Select(action => action.Action)
            .ToHashSet();
        return finding.Actions.All(action => knownActions.Contains(action.Action));
    }
}
