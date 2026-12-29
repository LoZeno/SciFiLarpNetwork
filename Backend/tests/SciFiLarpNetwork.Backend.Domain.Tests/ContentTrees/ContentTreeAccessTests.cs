using SciFiLarpNetwork.Backend.Domain.ContentTrees;

namespace SciFiLarpNetwork.Backend.Tests.Domain.ContentTrees;

public sealed class ContentTreeAccessTests
{
    private static readonly Guid Pad = Guid.NewGuid();
    private static readonly Guid Folder = Guid.NewGuid();
    private static readonly Guid Inner = Guid.NewGuid();
    private static readonly Guid Memo = Guid.NewGuid();

    [Fact]
    public void UnprotectedTreeOpensWithEverythingUnprotectedInIt()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 0), new(2, Folder, null, 0), new(3, Memo, Folder, 0)];

        Assert.Equal([Pad, Folder, Memo], OpenedBy(changes));
    }

    [Fact]
    public void ProtectedTreeHidesEverythingInIt()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 2), new(2, Memo, null, 0)];

        Assert.Equal([Pad], ReachedBy(changes));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(2, true)]
    [InlineData(3, true)]
    [InlineData(4, false)]
    public void HackedTreeOpensWhatHasNoHigherLevel(int level, bool isOpen)
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 3), new(2, Memo, null, level)];

        Assert.Equal(isOpen, OpenedBy(changes, new ContentNodeHack(Pad, 2)).Contains(Memo));
    }

    [Fact]
    public void LockedFolderIsReachedButNotWhatItHolds()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 0), new(2, Folder, null, 2), new(3, Memo, Folder, 0)];

        Assert.Equal([Pad, Folder], ReachedBy(changes));
    }

    [Fact]
    public void HackedFolderOpensUpToTheNextGate()
    {
        ContentLevelChange[] changes =
        [
            new(1, Pad, null, 0), new(2, Folder, null, 2), new(3, Inner, Folder, 5), new(4, Memo, Inner, 0)
        ];

        Assert.Equal([Pad, Folder, Inner], ReachedBy(changes, new ContentNodeHack(Folder, 4)));
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(5, 5)]
    public void EffectiveLevelIsTheHighestOnThePath(int level, int effectiveLevel)
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 2), new(2, Memo, null, level)];

        Assert.Equal(effectiveLevel, Of(changes, new ContentNodeHack(Pad, 2))[Memo].EffectiveLevel);
    }

    [Fact]
    public void RaisedNodeCloses()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 0), new(2, Memo, null, 2), new(3, Memo, null, 3)];

        Assert.DoesNotContain(Memo, OpenedBy(changes, new ContentNodeHack(Memo, 2)));
    }

    [Fact]
    public void RaisedNodeOpensAgainForAHackAtItsNewLevel()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 0), new(2, Memo, null, 2), new(3, Memo, null, 3)];

        Assert.Contains(Memo, OpenedBy(changes, new ContentNodeHack(Memo, 3)));
    }

    [Fact]
    public void NodeRaisedAndLoweredBackStaysClosed()
    {
        ContentLevelChange[] changes =
        [
            new(1, Pad, null, 0), new(2, Memo, null, 2), new(3, Memo, null, 3), new(4, Memo, null, 2)
        ];

        Assert.DoesNotContain(Memo, OpenedBy(changes, new ContentNodeHack(Memo, 2)));
    }

    [Fact]
    public void NodeRaisedToTheLevelAboveItStaysOpenWithItsParent()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 3), new(2, Memo, null, 1), new(3, Memo, null, 3)];

        Assert.Contains(Memo, OpenedBy(changes, new ContentNodeHack(Pad, 2)));
    }

    [Fact]
    public void MovedNodeCloses()
    {
        ContentLevelChange[] changes =
        [
            new(1, Pad, null, 0), new(2, Folder, null, 0), new(3, Memo, null, 2), new(4, Memo, Folder, 2)
        ];

        Assert.DoesNotContain(Memo, OpenedBy(changes, new ContentNodeHack(Memo, 3)));
    }

    [Fact]
    public void NodeMovedToAnOpenFolderOfItsLevelOpensWithIt()
    {
        ContentLevelChange[] changes =
        [
            new(1, Pad, null, 0), new(2, Folder, null, 2), new(3, Memo, null, 2), new(4, Memo, Folder, 2)
        ];

        Assert.Contains(Memo, OpenedBy(changes, new ContentNodeHack(Folder, 3)));
    }

    [Fact]
    public void HackedNodeWaitsBehindARaisedTree()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 3), new(2, Memo, null, 5), new(3, Pad, null, 4)];

        Assert.DoesNotContain(Memo, ReachedBy(changes, new ContentNodeHack(Pad, 2), new ContentNodeHack(Memo, 2)));
    }

    [Fact]
    public void WaitingNodeNeedsNoSecondHackOnceTheTreeIsOpenAgain()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 3), new(2, Memo, null, 5), new(3, Pad, null, 4)];

        Assert.Contains(Memo,
            OpenedBy(changes, new ContentNodeHack(Pad, 2), new ContentNodeHack(Memo, 2), new ContentNodeHack(Pad, 3)));
    }

    [Fact]
    public void LoweredTreeKeepsWhatItOpenedThoughItIsAGateNow()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 3), new(2, Folder, null, 2), new(3, Pad, null, 1)];

        Assert.Contains(Folder, OpenedBy(changes, new ContentNodeHack(Pad, 2)));
    }

    [Fact]
    public void TreeHackedAfterItWasLoweredDoesNotOpenTheNewGate()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 3), new(2, Folder, null, 2), new(3, Pad, null, 1)];

        Assert.DoesNotContain(Folder, OpenedBy(changes, new ContentNodeHack(Pad, 3)));
    }

    [Fact]
    public void NodeAddedToAHackedTreeWithAHigherLevelIsLocked()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 1), new(2, Memo, null, 2)];

        Assert.DoesNotContain(Memo, OpenedBy(changes, new ContentNodeHack(Pad, 1)));
    }

    [Fact]
    public void RemovedNodeIsNotReached()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 0), new(2, Memo, null, 0), new(3, Memo, null, 0, IsRemoved: true)];

        Assert.DoesNotContain(Memo, ReachedBy(changes));
    }

    [Fact]
    public void HackOfANodeRemovedSinceOpensNothing()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 0), new(2, Memo, null, 2), new(3, Memo, null, 0, IsRemoved: true)];

        Assert.Equal([Pad], OpenedBy(changes, new ContentNodeHack(Memo, 2)));
    }

    private static IReadOnlyDictionary<Guid, ContentNodeAccess> Of(ContentLevelChange[] changes, params ContentNodeHack[] hacks) =>
        ContentTreeAccess.Of(Pad, characterId: Guid.NewGuid(), changes, hacks);

    private static Guid[] ReachedBy(ContentLevelChange[] changes, params ContentNodeHack[] hacks) =>
        [.. Of(changes, hacks).Keys];

    private static Guid[] OpenedBy(ContentLevelChange[] changes, params ContentNodeHack[] hacks) =>
        [.. Of(changes, hacks).Where(node => node.Value.IsOpen).Select(node => node.Key)];
}
