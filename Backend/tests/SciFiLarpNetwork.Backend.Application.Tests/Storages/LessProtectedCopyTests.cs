using SciFiLarpNetwork.Backend.Application.Storages;

namespace SciFiLarpNetwork.Backend.Tests.Application.Storages;

public sealed class LessProtectedCopyTests
{
    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 2)]
    [InlineData(2, 3)]
    public void StorageAsProtectedAsTheSourceNeedsNoWarning(int source, int storage) =>
        Assert.Null(LessProtectedCopy.Of(source, storage));

    [Theory]
    [InlineData(1, 0)]
    [InlineData(3, 2)]
    public void LessProtectedStorageIsWarnedAboutWithBothLevels(int source, int storage) =>
        Assert.Equal(new LessProtectedCopy(source, storage), LessProtectedCopy.Of(source, storage));

    [Fact]
    public void HiddenLevelsAreLeftOutOfTheWarning() =>
        Assert.Equal(new LessProtectedCopy(null, null), LessProtectedCopy.Of(3, 2, showsLevels: false));
}
