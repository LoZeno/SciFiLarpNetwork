using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Tests.Infrastructure.ContentMarkdown;

public sealed class ContentBodyCheckTests
{
    private const string Harbour = "6f1c2d6e-1b3a-4a51-9d21-3c1f6a6f0b01";
    private const string Launch = "8a2e4b10-7c55-4e0f-8f0e-2d4a7b9c1e02";
    private const int Limit = 10;

    [Theory]
    [InlineData("![Harbour](http://example.com/harbour.png)", ContentBodyProblem.ExternalImage)]
    [InlineData("![](media:" + Harbour + ")", ContentBodyProblem.MissingMediaText)]
    [InlineData("![Harbour](media:not-a-guid)", ContentBodyProblem.InvalidMediaReference)]
    public void ScanProblemIsTheSharedProblem(string body, ContentBodyProblem problem) =>
        Assert.Equal(problem, ContentBodyMedia.Check(body, Limit).Problem);

    [Fact]
    public void BodyAtTheMediaLimitHasNoProblem() =>
        Assert.Null(ContentBodyMedia.Check(Pictures(Limit), Limit).Problem);

    [Fact]
    public void BodyOverTheMediaLimitHasTooManyMedia() =>
        Assert.Equal(ContentBodyProblem.TooManyMedia, ContentBodyMedia.Check(Pictures(Limit + 1), Limit).Problem);

    [Fact]
    public void RefusedBodyHasNoEmbeds() =>
        Assert.Empty(ContentBodyMedia.Check(Pictures(Limit + 1), Limit).Embeds);

    [Fact]
    public void MediaIdsAreEachMediaOnceInDocumentOrder() =>
        Assert.Equal(
            [Guid.Parse(Launch), Guid.Parse(Harbour)],
            ContentBodyMedia.Check($"![Launch](media:{Launch})\n\n![Harbour](media:{Harbour})\n\n![Again](media:{Launch}?loop)", Limit).MediaIds);

    private static string Pictures(int count) =>
        string.Join("\n\n", Enumerable.Repeat($"![Harbour](media:{Harbour})", count));
}
