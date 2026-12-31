using SciFiLarpNetwork.Backend.Domain.Breaches;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Breaches;

/// <summary>When a message of a breached inbox is open to the hacker (WEBFORM-12).</summary>
public sealed class MessageLockTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 31, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, 0, false, 0)]
    [InlineData(0, 0, true, 1)]
    [InlineData(0, 3, true, 4)]
    [InlineData(5, 3, false, 5)]
    [InlineData(5, 3, true, 6)]
    public void HidingAddsOneToTheHigherLevel(int ownLevel, int inboxLevel, bool isHidden, int expected) =>
        Assert.Equal(expected, Lock(ownLevel, isHidden, Step(1, inboxLevel)).Level);

    [Theory]
    [InlineData(0, 0, false, true)]
    [InlineData(0, 0, true, false)]
    [InlineData(0, 3, false, true)]
    [InlineData(3, 3, false, true)]
    [InlineData(0, 3, true, false)]
    [InlineData(5, 3, false, false)]
    [InlineData(5, 3, true, false)]
    public void OnlyMessagesNoHarderThanTheInboxOpenWithIt(int ownLevel, int inboxLevel, bool isHidden, bool expected) =>
        Assert.Equal(expected, Lock(ownLevel, isHidden, Step(1, inboxLevel)).IsOpenTo([1], []));

    [Fact]
    public void WonChallengeOpensTheHarderMessage() =>
        Assert.True(Lock(5, isHidden: false, Step(1, 3)).IsOpenTo([1], [new MessageHack(5, 1)]));

    [Fact]
    public void MessageHiddenAfterItWasHackedLocksAgain() =>
        Assert.False(Lock(5, isHidden: true, Step(1, 3)).IsOpenTo([1], [new MessageHack(5, 1)]));

    [Fact]
    public void WonChallengeOpensTheHiddenMessage() =>
        Assert.True(Lock(5, isHidden: true, Step(1, 3)).IsOpenTo([1], [new MessageHack(6, 1)]));

    [Fact]
    public void RaisedInboxLocksTheHiddenMessageAgain() =>
        Assert.False(Lock(0, isHidden: true, Step(1, 1), Step(2, 3)).IsOpenTo([1, 2], [new MessageHack(2, 1)]));

    [Fact]
    public void InboxRaisedBelowTheLevelOfAHiddenMessageLeavesItOpen() =>
        Assert.True(Lock(5, isHidden: true, Step(1, 1), Step(2, 3)).IsOpenTo([1, 2], [new MessageHack(6, 1)]));

    [Fact]
    public void LoweredInboxLeavesTheHiddenMessageOpen() =>
        Assert.True(Lock(0, isHidden: true, Step(1, 3), Step(2, 1)).IsOpenTo([1], [new MessageHack(4, 1)]));

    [Fact]
    public void LoweredInboxLeavesTheHarderMessageOpen() =>
        Assert.True(Lock(2, isHidden: false, Step(1, 3), Step(2, 1)).IsOpenTo([1], []));

    [Fact]
    public void InboxLoweredBeforeItWasOpenedLocksTheHarderMessage() =>
        Assert.False(Lock(2, isHidden: false, Step(1, 3), Step(2, 1)).IsOpenTo([2], []));

    [Fact]
    public void HarderMessageThatCameAfterTheInboxWasLoweredIsLocked() =>
        Assert.False(new MessageLock(2, false, Start.AddHours(3), [Step(1, 3), Step(2, 1)]).IsOpenTo([1], []));

    [Fact]
    public void InboxRaisedAndNotHackedAgainOpensNothingMore() =>
        Assert.False(Lock(2, isHidden: false, Step(1, 1), Step(2, 3), Step(3, 1)).IsOpenTo([1], []));

    [Fact]
    public void HarderMessageThatOpenedWithTheInboxLocksWhenTheInboxIsRaised() =>
        Assert.False(Lock(3, isHidden: false, Step(1, 3), Step(2, 1), Step(3, 2)).IsOpenTo([1, 3], []));

    [Fact]
    public void MessageOpenedBeforeTheInboxWasRaisedNeedsNoSecondHack() =>
        Assert.True(Lock(5, isHidden: false, Step(1, 1), Step(2, 3)).IsOpenTo([1, 2], [new MessageHack(5, 1)]));

    private static MessageLock Lock(int ownLevel, bool isHidden, params InboxLevelStep[] levels) =>
        new(ownLevel, isHidden, Start, levels);

    /// <summary>A level given one hour after the one before it, the first one an hour after the message was sent.</summary>
    private static InboxLevelStep Step(int version, int level) => new(version, level, Start.AddHours(version));
}
