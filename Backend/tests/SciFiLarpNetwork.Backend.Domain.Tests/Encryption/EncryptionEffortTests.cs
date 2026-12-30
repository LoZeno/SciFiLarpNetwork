using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Encryption;

public sealed class EncryptionEffortTests
{
    private static readonly HackingSettings Defaults = HackingSettings.Default;
    private static readonly HackingSettings Unlimited = Defaults with { LimitsEncryptionTime = false };

    [Theory]
    [InlineData(1, 30)]
    [InlineData(3, 90)]
    [InlineData(40, 1200)]
    [InlineData(int.MaxValue, 64424509410)]
    public void OneFileTakesTheTimeOfItsLevels(int level, long seconds) =>
        Assert.Equal(seconds, EncryptionEffort.Seconds(Defaults, EncryptionScope.OneItem(0), level));

    [Theory]
    [InlineData(0, 3, 90)]
    [InlineData(1, 3, 90)]
    [InlineData(3, 3, 135)]
    [InlineData(6, 3, 270)]
    [InlineData(10, 4, 600)]
    [InlineData(100, 1, 900)]
    public void FolderTakesHalfTheTimeOfItsFiles(int files, int level, long seconds) =>
        Assert.Equal(seconds, EncryptionEffort.Seconds(Defaults, Folder(files), level));

    [Theory]
    [InlineData(0, 4, 600)]
    [InlineData(10, 1, 150)]
    [InlineData(20, 1, 300)]
    public void WholeCountsAtLeastTenItems(int items, int level, long seconds) =>
        Assert.Equal(seconds, EncryptionEffort.Seconds(Defaults, Whole(items), level));

    [Fact]
    public void RaisingAWholePaysOnlyForTheLevelsGained() =>
        Assert.Equal(450, EncryptionEffort.Seconds(Defaults, EncryptionScope.Whole(1, Enumerable.Repeat(1, 10)), 4));

    [Fact]
    public void WithoutALimitALargeFolderTakesItsWholeTime() =>
        Assert.Equal(1500, EncryptionEffort.Seconds(Unlimited, Folder(100), 1));

    [Fact]
    public void ChangedLimitIsTheLongestTime() =>
        Assert.Equal(120, EncryptionEffort.Seconds(Defaults with { LongestEncryptionMinutes = 2 }, Folder(100), 1));

    [Theory]
    [InlineData(1, 90)]
    [InlineData(80, 720)]
    [InlineData(99, 891)]
    public void ChangedGroupCostChangesTheTimeOfAFolder(int percent, long seconds) =>
        Assert.Equal(seconds, EncryptionEffort.Seconds(Defaults with { EncryptionGroupPercent = percent }, Folder(10), 3));

    [Fact]
    public void ChangedMinimumChangesTheTimeOfAnEmptyWhole() =>
        Assert.Equal(300, EncryptionEffort.Seconds(Defaults with { EncryptionMinimumItems = 5 }, Whole(0), 4));

    [Fact]
    public void PartOfASecondIsRoundedUp() =>
        Assert.Equal(2, EncryptionEffort.Seconds(Defaults with { EncryptionSecondsPerLevel = 1 }, Folder(3), 1));

    [Theory]
    [InlineData(3)]
    [InlineData(7)]
    public void FileAtTheNewLevelOrAboveAddsNothing(int protectedLevel) =>
        Assert.Equal(135, EncryptionEffort.Seconds(Defaults, EncryptionScope.Folder(0, [0, 0, 0, protectedLevel]), 3));

    [Theory]
    [InlineData(4)]
    [InlineData(2)]
    public void EncryptionThatGainsNothingTakesTheTimeOfOneLevel(int level) =>
        Assert.Equal(30, EncryptionEffort.Seconds(Defaults, EncryptionScope.OneItem(4), level));

    [Theory]
    [InlineData(30, 90)]
    [InlineData(0, 1)]
    public void KeysAreThoseOfTheCapAndAtLeastOne(long seconds, long keys) =>
        Assert.Equal(keys, EncryptionEffort.Keys(Defaults, seconds));

    private static EncryptionScope Folder(int files) => EncryptionScope.Folder(0, Enumerable.Repeat(0, files));

    private static EncryptionScope Whole(int items) => EncryptionScope.Whole(0, Enumerable.Repeat(0, items));
}
