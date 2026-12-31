using SciFiLarpNetwork.Backend.Domain.BreachAlerts;
using SciFiLarpNetwork.Backend.Domain.Breaches;
using SciFiLarpNetwork.Backend.Domain.Events.BreachEvents;
using SciFiLarpNetwork.Backend.Domain.Hacking;

namespace SciFiLarpNetwork.Backend.Tests.Domain.BreachAlerts;

public sealed class TrackedSpanTests
{
    private static readonly DateOnly Today = new(2026, 12, 31);
    private static readonly DateTimeOffset Now = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);
    private static readonly BreachStarted First = Breach(Today);
    private static readonly BreachStarted Second = Breach(Today, hackerLevel: 4);

    [Fact]
    public void ReachesBackToTheFirstBreachOfTheDay() =>
        Assert.Equal(["Memo"], NamesOf(TrackedSpan.Of([First, Opened(First, "Memo"), Second], Today, Second.BreachId)));

    [Fact]
    public void LeavesOutALaterBreach() =>
        Assert.Empty(TrackedSpan.Of([First, Second, Opened(Second, "Memo")], Today, First.BreachId).Acts);

    [Fact]
    public void LeavesOutAnotherGameDay()
    {
        var yesterday = Breach(Today.AddDays(-1));

        Assert.Empty(TrackedSpan.Of([yesterday, Opened(yesterday, "Memo"), First], Today, First.BreachId).Acts);
    }

    [Fact]
    public void LeavesOutABreachFromBeforeAlerts()
    {
        var old = First with { BreachId = Guid.NewGuid(), Watch = null };

        Assert.Empty(TrackedSpan.Of([old, Opened(old, "Memo"), First], Today, First.BreachId).Acts);
    }

    [Fact]
    public void HasTheHighestLevelOfTheHacker() =>
        Assert.Equal(4, TrackedSpan.Of([Second, First], Today, First.BreachId).HackerLevel);

    [Fact]
    public void ACopiedAttachmentIsAnActionOnItsMessage()
    {
        var message = Item("← #kael@enemy · 2026-12-31 11:00", HackingTarget.Message);
        var copied = new BreachItemCopied(First.BreachId, First.CharacterId, First.NetworkId, First.DeviceId, message,
            Guid.NewGuid(), Now, "Dock map");

        Assert.Equal((message.Name, HackedAction.AttachmentCopied),
            TrackedSpan.Of([First, copied], Today, First.BreachId).Acts.Select(act => (act.Thing.Name, act.Action)).Single());
    }

    [Fact]
    public void AnOpenedInboxGoesByItsLabel()
    {
        var opened = new BreachNodeOpened(First.BreachId, First.CharacterId, First.NetworkId, First.DeviceId, BreachNodeKind.Inbox,
            Guid.NewGuid(), "#raven@enemy", "Mira Sol", 0, 0, null, Now);

        Assert.Equal(["#raven@enemy"], NamesOf(TrackedSpan.Of([First, opened], Today, First.BreachId)));
    }

    [Fact]
    public void AChangedStoryGoesByItsNewHeadline()
    {
        var changed = new BreachStoryChanged(First.BreachId, First.CharacterId, First.NetworkId, First.DeviceId, Guid.NewGuid(),
            "Fleet arrives", "Fleet destroyed", Now);

        Assert.Equal(["Fleet destroyed"], NamesOf(TrackedSpan.Of([First, changed], Today, First.BreachId)));
    }

    [Fact]
    public void APlantedStoryGoesByItsHeadline()
    {
        var planted = new BreachStoryPlanted(First.BreachId, First.CharacterId, First.NetworkId, First.DeviceId, Guid.NewGuid(),
            "Reactor leaks", 2, Guid.NewGuid(), Now);

        Assert.Equal(("Reactor leaks", HackedAction.Planted),
            TrackedSpan.Of([First, planted], Today, First.BreachId).Acts.Select(act => (act.Thing.Name, act.Action)).Single());
    }

    private static string[] NamesOf(TrackedSpan span) => [.. span.Acts.Select(act => act.Thing.Name)];

    private static BreachStarted Breach(DateOnly gameDay, int hackerLevel = 1) =>
        new(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), "Enemy", 1, Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Now,
            new BreachWatch(Guid.NewGuid(), gameDay, hackerLevel, "Bridge console", 3, 10, IsRemote: false));

    private static BreachItemOpened Opened(BreachStarted breach, string name) =>
        new(breach.BreachId, breach.CharacterId, breach.NetworkId, breach.DeviceId, Item(name, HackingTarget.PersonalFile), 1,
            null, Now);

    private static BreachedItem Item(string name, HackingTarget target) =>
        new(target, Guid.NewGuid(), Guid.NewGuid(), "#raven@enemy", name, $"{name} · Mira Sol", 0);
}
