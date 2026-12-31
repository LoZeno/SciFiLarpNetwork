using SciFiLarpNetwork.Backend.Domain.BreachAlerts;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Tests.Domain.BreachAlerts;

public sealed class HackedActsTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);
    private static readonly HackedThing Memo = Thing(HackingTarget.PersonalFile, "Memo");
    private static readonly HackedThing Map = Thing(HackingTarget.PersonalFile, "Map");
    private static readonly HackedThing Story = Thing(HackingTarget.NewsStory, "Fleet arrives");

    [Fact]
    public void NothingDoneIsNothingToFind() => Assert.Null(HackedActs.FindNewest([], []));

    [Fact]
    public void TheThingTouchedLastIsFoundFirst() =>
        Assert.Equal(Memo, HackedActs.FindNewest(
            [Act(Memo, HackedAction.Opened, 0), Act(Map, HackedAction.Opened, 1), Act(Memo, HackedAction.Copied, 2)], [])!.Thing);

    [Fact]
    public void AFoundThingIsNotFoundAgain()
    {
        HackedAct[] acts = [Act(Map, HackedAction.Opened, 0), Act(Memo, HackedAction.Opened, 1)];

        Assert.Equal(Map, HackedActs.FindNewest(acts, [HackedActs.FindNewest(acts, [])!])!.Thing);
    }

    [Fact]
    public void DoingTheSameAgainDoesNotBringAThingBack()
    {
        HackedAct[] acts = [Act(Memo, HackedAction.Opened, 0)];

        Assert.Null(HackedActs.FindNewest([.. acts, Act(Memo, HackedAction.Opened, 1)], [HackedActs.FindNewest(acts, [])!]));
    }

    [Fact]
    public void DoingSomethingNewToAFoundThingBringsItBackWithBothActions()
    {
        HackedAct[] acts = [Act(Memo, HackedAction.Opened, 0)];

        Assert.Equal(
            [new HackedThingAction(HackedAction.Opened, Start), new HackedThingAction(HackedAction.Copied, Start.AddMinutes(1))],
            HackedActs.FindNewest([.. acts, Act(Memo, HackedAction.Copied, 1)], [HackedActs.FindNewest(acts, [])!])!.Actions);
    }

    [Fact]
    public void OpeningAgainDoesNotHideThatItWasCopied() =>
        Assert.Equal(
            [
                new HackedThingAction(HackedAction.Copied, Start.AddMinutes(1)),
                new HackedThingAction(HackedAction.Opened, Start.AddMinutes(2))
            ],
            HackedActs.FindNewest(
                [Act(Memo, HackedAction.Opened, 0), Act(Memo, HackedAction.Copied, 1), Act(Memo, HackedAction.Opened, 2)],
                [])!.Actions);

    [Fact]
    public void APlantedStoryThatWasChangedShowsBoth() =>
        Assert.Equal([HackedAction.Planted, HackedAction.Changed],
            HackedActs.FindNewest([Act(Story, HackedAction.Planted, 0), Act(Story, HackedAction.Changed, 1)], [])!
                .Actions.Select(done => done.Action));

    [Fact]
    public void AThingHasTheNameItHadLast()
    {
        var renamed = Story with { Name = "Fleet destroyed" };

        Assert.Equal(renamed,
            HackedActs.FindNewest([Act(Story, HackedAction.Changed, 0), Act(renamed, HackedAction.Changed, 1)], [])!.Thing);
    }

    private static HackedThing Thing(HackingTarget target, string name) => new(target, Guid.NewGuid(), null, name, name);

    private static HackedAct Act(HackedThing thing, HackedAction action, int minute) =>
        new(thing, action, Start.AddMinutes(minute));
}
