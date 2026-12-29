using SciFiLarpNetwork.Backend.Domain.ContentTrees;

namespace SciFiLarpNetwork.Backend.Tests.Domain.ContentTrees;

/// <summary>What stays open to a character who encrypted something in a tree, and what does not (SPEC-67).</summary>
public sealed class ContentTreeEncryptionTests
{
    private static readonly Guid Vex = Guid.NewGuid();
    private static readonly Guid Kira = Guid.NewGuid();
    private static readonly Guid Pad = Guid.NewGuid();
    private static readonly Guid OuterFolder = Guid.NewGuid();
    private static readonly Guid Folder = Guid.NewGuid();
    private static readonly Guid Memo = Guid.NewGuid();

    [Fact]
    public void EncryptedTreeStaysOpenToTheCharacterWhoEncryptedIt()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 0), new(2, Memo, null, 0), Encrypted(3, Pad, null, 4, Vex, Pad, Memo)];

        Assert.Equal([Pad, Memo], OpenTo(Vex, changes));
    }

    [Fact]
    public void EncryptedTreeClosesToEveryoneElse()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 0), new(2, Memo, null, 0), Encrypted(3, Pad, null, 4, Vex, Pad, Memo)];

        Assert.Empty(OpenTo(Kira, changes));
    }

    [Fact]
    public void EncryptionClosesWhatSomeoneElseHadHacked()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 0), new(2, Memo, null, 2), Encrypted(3, Memo, null, 4, Vex, Memo)];

        Assert.DoesNotContain(Memo, OpenTo(Kira, changes, new ContentNodeHack(Memo, 2)));
    }

    [Fact]
    public void FileHackedAndThenEncryptedStaysOpenWhenTheHackEnds()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 0), new(2, Memo, null, 2), Encrypted(3, Memo, null, 4, Vex, Memo)];

        Assert.Contains(Memo, OpenTo(Vex, changes));
    }

    [Fact]
    public void FolderLockedWhenTheTreeWasEncryptedStaysLocked()
    {
        Assert.DoesNotContain(Folder, OpenTo(Vex, LockedFolderInEncryptedPad()));
    }

    [Fact]
    public void ThatFolderOpensByAHackAtItsOwnLevelWithTheLowerFileInIt()
    {
        Assert.Equal([Pad, Folder, Memo], OpenTo(Vex, LockedFolderInEncryptedPad(), new ContentNodeHack(Folder, 4)));
    }

    [Fact]
    public void ThatFolderOpensToAnotherCharacterWhoHacksTheTree()
    {
        Assert.Contains(Folder, OpenTo(Kira, LockedFolderInEncryptedPad(), new ContentNodeHack(Pad, 4)));
    }

    [Fact]
    public void ThatFolderStaysLockedWhenItIsMovedWithinTheTree()
    {
        var inner = Guid.NewGuid();
        ContentLevelChange[] changes = [.. LockedFolderInEncryptedPad(), new(5, inner, null, 0), new(6, Folder, inner, 3)];

        Assert.DoesNotContain(Folder, OpenTo(Vex, changes));
    }

    [Theory]
    [InlineData(3)]
    [InlineData(4)]
    public void LockedFileStaysLockedWhenItsFolderIsRaisedToALevelTheCharacterGave(int folderLevel)
    {
        ContentLevelChange[] changes = [.. LockedMemoInEncryptedPad(), new(5, Folder, null, folderLevel)];

        Assert.Equal([Pad, Folder], OpenTo(Vex, changes));
    }

    [Fact]
    public void LockedFileStaysLockedInALaterFolderThatOpensByTheLevelTheCharacterGave()
    {
        var later = Guid.NewGuid();
        ContentLevelChange[] changes = [.. LockedMemoInEncryptedPad(), new(5, later, null, 3), new(6, Memo, later, 3)];

        Assert.DoesNotContain(Memo, OpenTo(Vex, changes));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void LockedFileInARaisedFolderStaysLockedAfterAnotherEncryption(bool isFolderEncrypted)
    {
        var encrypted = isFolderEncrypted
            ? Encrypted(6, Folder, null, 5, Vex, Folder)
            : Encrypted(6, Pad, null, 5, Vex, Pad, Folder);
        ContentLevelChange[] changes = [.. LockedMemoInEncryptedPad(), new(5, Folder, null, 3), encrypted];

        Assert.DoesNotContain(Memo, OpenTo(Vex, changes));
    }

    [Fact]
    public void LockedFileInARaisedFolderOpensByItsOwnHack()
    {
        ContentLevelChange[] changes = [.. LockedMemoInEncryptedPad(), new(5, Folder, null, 3)];

        Assert.Contains(Memo, OpenTo(Vex, changes, new ContentNodeHack(Memo, 5)));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LockedFileLoweredToTheLevelOfAHackedFolderOpensAlsoWhenThatHackHasEnded(bool hackLasts)
    {
        ContentLevelChange[] changes =
        [
            new(1, Pad, null, 0), new(2, Folder, null, 3), new(3, Memo, Folder, 5),
            EncryptedPassing([Pad, Folder], 4, Pad, null, 6, Vex, Pad, Folder), new(5, Memo, Folder, 3)
        ];

        Assert.Contains(Memo, OpenTo(Vex, changes, hackLasts ? [new ContentNodeHack(Folder, 3)] : []));
    }

    [Fact]
    public void RaisedFolderOpenOnlyByTheLevelTheCharacterGaveIsNotPassed()
    {
        var access = ContentTreeAccess.Of(Pad, Vex, RaisedFolderInAHackedPad(), [new ContentNodeHack(Pad, 4)]);

        Assert.Equal(new ContentNodeAccess(IsOpen: true, Level: 3, EffectiveLevel: 4, IsPassed: false), access[Folder]);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void LockedFileInThatFolderStaysLockedAfterTheHackedPadIsEncrypted(bool hackLasts)
    {
        ContentLevelChange[] changes =
        [
            .. RaisedFolderInAHackedPad(),
            EncryptedPassing([Pad, OuterFolder], 7, Pad, null, 5, Vex, Pad, OuterFolder, Folder)
        ];

        Assert.DoesNotContain(Memo, OpenTo(Vex, changes, hackLasts ? [new ContentNodeHack(Pad, 4)] : []));
    }

    [Theory]
    [InlineData(0, true)]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void WhatArrivesLaterFollowsTheGateRule(int level, bool isOpen)
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 0), Encrypted(2, Pad, null, 4, Vex, Pad), new(3, Memo, null, level)];

        Assert.Equal(isOpen, OpenTo(Vex, changes).Contains(Memo));
    }

    [Fact]
    public void FileInAnEncryptedTreeRaisedAboveItNeedsAHack()
    {
        ContentLevelChange[] changes =
        [
            new(1, Pad, null, 0), new(2, Memo, null, 0), Encrypted(3, Pad, null, 4, Vex, Pad, Memo), new(4, Memo, null, 6)
        ];

        Assert.DoesNotContain(Memo, OpenTo(Vex, changes));
    }

    [Theory]
    [InlineData(4, true)]
    [InlineData(5, false)]
    public void FileMovedInAnEncryptedTreeOpensWithItsNewFolder(int folderLevel, bool isOpen)
    {
        ContentLevelChange[] changes =
        [
            new(1, Pad, null, 0), new(2, Memo, null, 0), Encrypted(3, Pad, null, 4, Vex, Pad, Memo),
            new(4, Folder, null, folderLevel), new(5, Memo, Folder, 0)
        ];

        Assert.Equal(isOpen, OpenTo(Vex, changes).Contains(Memo));
    }

    [Fact]
    public void EncryptedFileMovedByAGameMasterCloses()
    {
        ContentLevelChange[] changes = [.. EncryptedMemo(), new(4, Folder, null, 0), new(5, Memo, Folder, 3)];

        Assert.DoesNotContain(Memo, OpenTo(Vex, changes));
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(2, true)]
    public void EncryptedFileClosesWhenRaisedButNotWhenLowered(int level, bool isOpen)
    {
        ContentLevelChange[] changes = [.. EncryptedMemo(), new(4, Memo, null, level)];

        Assert.Equal(isOpen, OpenTo(Vex, changes).Contains(Memo));
    }

    [Fact]
    public void EncryptedFileClosesWhenSomeoneElseEncryptsItAgain()
    {
        ContentLevelChange[] changes = [.. EncryptedMemo(), Encrypted(4, Memo, null, 5, Kira, Memo)];

        Assert.DoesNotContain(Memo, OpenTo(Vex, changes));
    }

    [Fact]
    public void EncryptedFileWaitsBehindATreeSomeoneElseEncrypted()
    {
        ContentLevelChange[] changes = [.. EncryptedMemo(), Encrypted(4, Pad, null, 2, Kira, Pad)];

        Assert.Empty(OpenTo(Vex, changes));
    }

    [Fact]
    public void WaitingFileNeedsNoHackOfItsOwn()
    {
        ContentLevelChange[] changes = [.. EncryptedMemo(), Encrypted(4, Pad, null, 2, Kira, Pad)];

        Assert.Equal([Pad, Memo], OpenTo(Vex, changes, new ContentNodeHack(Pad, 4)));
    }

    [Fact]
    public void EncryptedFileRestoredToItsFolderIsOpenAgain()
    {
        Assert.Contains(Memo, OpenTo(Vex, RemovedAndRestored(Folder)));
    }

    [Fact]
    public void EncryptedFileRestoredToTheTopIsClosed()
    {
        Assert.DoesNotContain(Memo, OpenTo(Vex, RemovedAndRestored(null)));
    }

    [Fact]
    public void EffectiveLevelCountsTheEncryptionForTheCharacterToo()
    {
        ContentLevelChange[] changes = [new(1, Pad, null, 0), new(2, Memo, null, 1), Encrypted(3, Pad, null, 4, Vex, Pad, Memo)];

        Assert.Equal(4, ContentTreeAccess.Of(Pad, Vex, changes, [])[Memo].EffectiveLevel);
    }

    /// <summary>A level 3 folder with a level 2 file, locked for Vex in the tree Vex then encrypts at level 4.</summary>
    private static ContentLevelChange[] LockedFolderInEncryptedPad() =>
        [new(1, Pad, null, 0), new(2, Folder, null, 3), new(3, Memo, Folder, 2), Encrypted(4, Pad, null, 4, Vex, Pad)];

    /// <summary>A level 3 file in an open folder, locked for Vex in the tree Vex then encrypts at level 4.</summary>
    private static ContentLevelChange[] LockedMemoInEncryptedPad() =>
        [new(1, Pad, null, 0), new(2, Folder, null, 0), new(3, Memo, Folder, 3), Encrypted(4, Pad, null, 4, Vex, Pad, Folder)];

    /// <summary>
    /// Vex hacks the level 1 tree and encrypts the outer folder at 4 while the level 3 file is locked. Then the folder that
    /// holds the file is raised to 3.
    /// </summary>
    private static ContentLevelChange[] RaisedFolderInAHackedPad() =>
    [
        new(1, Pad, null, 1), new(2, OuterFolder, null, 0), new(3, Folder, OuterFolder, 0), new(4, Memo, Folder, 3),
        EncryptedPassing([OuterFolder, Folder], 5, OuterFolder, null, 4, Vex, OuterFolder, Folder),
        new(6, Folder, OuterFolder, 3)
    ];

    private static ContentLevelChange[] EncryptedMemo() =>
        [new(1, Pad, null, 0), new(2, Memo, null, 0), Encrypted(3, Memo, null, 3, Vex, Memo)];

    private static ContentLevelChange[] RemovedAndRestored(Guid? restoredTo) =>
    [
        new(1, Pad, null, 0), new(2, Folder, null, 0), new(3, Memo, Folder, 0), Encrypted(4, Memo, Folder, 3, Vex, Memo),
        new(5, Memo, null, 0, IsRemoved: true), new(6, Memo, restoredTo, 3)
    ];

    private static ContentLevelChange Encrypted(long version, Guid nodeId, Guid? parentId, int level, Guid characterId,
        params Guid[] openNodeIds) =>
        EncryptedPassing([], version, nodeId, parentId, level, characterId, openNodeIds);

    private static ContentLevelChange EncryptedPassing(Guid[] passedNodeIds, long version, Guid nodeId, Guid? parentId,
        int level, Guid characterId, params Guid[] openNodeIds) =>
        new(version, nodeId, parentId, level) { Encryption = new ContentEncryption(characterId, openNodeIds, passedNodeIds) };

    private static Guid[] OpenTo(Guid characterId, ContentLevelChange[] changes, params ContentNodeHack[] hacks) =>
        [.. ContentTreeAccess.Of(Pad, characterId, changes, hacks).Where(node => node.Value.IsOpen).Select(node => node.Key)];
}
