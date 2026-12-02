using SciFiLarpNetwork.Backend.Domain.Media;

namespace SciFiLarpNetwork.Backend.Tests.Domain.Media;

public sealed class MediaOriginsTests
{
    [Fact]
    public void TheApiNameIsTheJsonEnumName() =>
        Assert.Equal("news", MediaOrigins.Name(MediaOrigin.News));

    [Fact]
    public void AnOriginIsReadByItsApiName() =>
        Assert.Equal((true, MediaOrigin.News), (MediaOrigins.TryParse("news", out var origin), origin));

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0")]
    [InlineData("News")]
    [InlineData("datapads")]
    [InlineData("../news")]
    public void OnlyTheFixedApiNamesAreRead(string? name) =>
        Assert.False(MediaOrigins.TryParse(name, out _));
}
