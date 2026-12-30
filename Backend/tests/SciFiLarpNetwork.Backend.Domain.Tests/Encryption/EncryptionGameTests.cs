using SciFiLarpNetwork.Backend.Domain.Encryption;
using SciFiLarpNetwork.Backend.Domain.GameSettings;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Encryption;

public sealed class EncryptionGameTests
{
    private static readonly EncryptionGame ThreeFiles = new(HackingSettings.Default, FolderWith(3));

    [Fact]
    public void ChoicesHaveTheTimeOfEachLevel() =>
        Assert.Equal([new EncryptionChoice(2, 90), new EncryptionChoice(3, 135)], ThreeFiles.Choices(2, 3));

    [Fact]
    public void NoLevelIsLeftBelowTheLowest() => Assert.Empty(ThreeFiles.Choices(3, 2));

    [Fact]
    public void MoveOffersOnlyTheLevelOfItsFolder() =>
        Assert.Equal([3], (ThreeFiles with { OnlyLevel = 3 }).Choices(1, 5).Select(choice => choice.Level));

    [Fact]
    public void MoveOffersNothingBelowTheLevelOfItsFolder() =>
        Assert.Empty((ThreeFiles with { OnlyLevel = 3 }).Choices(1, 2));

    [Theory]
    [InlineData(2, false)]
    [InlineData(3, false)]
    [InlineData(4, true)]
    public void GameIsOutgrownByMoreFiles(int files, bool isOutgrown) =>
        Assert.Equal(isOutgrown, ThreeFiles.IsOutgrownBy(FolderWith(files), 2));

    [Fact]
    public void FilesAddedBeyondTheLongestTimeStillOutgrowTheGame() =>
        Assert.True(new EncryptionGame(HackingSettings.Default, FolderWith(100)).IsOutgrownBy(FolderWith(101), 1));

    [Theory]
    [InlineData(1, 4, true)]
    [InlineData(4, 4, false)]
    public void GameIsOutgrownWhenAnyLevelToChooseNeedsMore(int lowest, int highest, bool isOutgrown)
    {
        var game = new EncryptionGame(HackingSettings.Default, EncryptionScope.Folder(0, [0, 0, 2, 2, 2, 2]));

        Assert.Equal(isOutgrown, game.IsOutgrownBy(FolderWith(4), lowest, highest));
    }

    [Theory]
    [InlineData(0, 2, 2, true)]
    [InlineData(29, 2, 2, true)]
    [InlineData(30, 2, 2, false)]
    [InlineData(20, 1, 2, false)]
    public void PlayingAnewIsShorterOnlyWhenItIsAtEveryLevel(int playedSeconds, int lowest, int highest, bool isShorter) =>
        Assert.Equal(isShorter, ThreeFiles.IsLongerThan(new EncryptionGame(HackingSettings.Default, FolderWith(2)),
            TimeSpan.FromSeconds(playedSeconds), lowest, highest));

    [Theory]
    [InlineData(3, 1)]
    [InlineData(2, 60)]
    public void PlayingAnewIsNotShorterForOtherSettings(int files, int secondsPerLevel) =>
        Assert.False(ThreeFiles.IsLongerThan(
            new EncryptionGame(HackingSettings.Default with { EncryptionSecondsPerLevel = secondsPerLevel }, FolderWith(files)),
            TimeSpan.Zero, 2, 2));

    private static EncryptionScope FolderWith(int files) => EncryptionScope.Folder(0, Enumerable.Repeat(0, files));
}
