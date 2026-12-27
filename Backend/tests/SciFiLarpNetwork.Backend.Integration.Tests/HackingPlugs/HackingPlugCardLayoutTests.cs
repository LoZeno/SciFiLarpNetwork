using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Domain.HackingPlugs;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace SciFiLarpNetwork.Backend.Tests.Integration.HackingPlugs;

/// <summary>
/// The default card folds like a book: the first page of the PDF is the outside, with the front on the right, and the
/// second page is the inside, with the details on the left and the code on the right.
/// </summary>
[Trait("Category", "Typst")]
[Collection("HackingPlugs database")]
public sealed class HackingPlugCardLayoutTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string Code = "K7QM-3XRP-W9TD-H4VN";
    private const int CardsPerPage = 4;

    private static readonly PlugCard Card = new("Spike", PlugPower.Guarantee(5), PlugUsageMode.Limited, 37, Code);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task OutsideShowsOnlyTheNameOnTheFront()
    {
        using var pdf = await RenderAsync(Card);

        Assert.Equal((string.Empty, "Spike"), Panels(pdf.GetPage(1)));
    }

    [Fact]
    public async Task InsideShowsTheDetailsOnTheLeftAndTheCodeOnTheRight()
    {
        using var pdf = await RenderAsync(Card);

        Assert.Equal(("KIND Guarantee STRENGTH Level 5 USE Limited USES 37", $"CODE {Code}"), Panels(pdf.GetPage(2)));
    }

    [Theory]
    [InlineData(PlugUsageMode.SingleUse, 1)]
    [InlineData(PlugUsageMode.Permanent, null)]
    public async Task OnlyLimitedPlugsShowTheirUses(PlugUsageMode usageMode, int? uses)
    {
        using var pdf = await RenderAsync(Card with { UsageMode = usageMode, RemainingUses = uses });

        Assert.DoesNotContain("USES", Panels(pdf.GetPage(2)).Left);
    }

    [Fact]
    public async Task BoostCardShowsItsLevelsAndCeiling()
    {
        using var pdf = await RenderAsync(Card with { Power = PlugPower.Boost(1.5m, 7) });

        Assert.Contains("KIND Boost STRENGTH +1.5, up to 7", Panels(pdf.GetPage(2)).Left);
    }

    [Fact]
    public async Task FifthCardStartsANewSheet()
    {
        using var pdf = await RenderAsync([.. Enumerable.Repeat(Card, 5)]);

        Assert.Equal(4, pdf.NumberOfPages);
    }

    [Theory]
    [InlineData('W', ' ')]
    [InlineData('W', '\u00A0')]
    public async Task LongestNameStaysOnTheFront(char letter, char separator)
    {
        var name = string.Join(separator, Enumerable.Repeat(new string(letter, separator == ' ' ? 64 : 7), separator == ' ' ? 1 : 8));

        using var pdf = await RenderAsync(Card with { Name = name });

        var page = pdf.GetPage(1);
        Assert.Equal(name.Count(character => character == letter), page.Letters.Count(printed =>
            printed.Value.StartsWith(letter) && printed.BoundingBox.Left >= page.Width / 2 && printed.BoundingBox.Right <= page.Width
            && printed.BoundingBox.Bottom >= page.Height - page.Height / CardsPerPage));
    }

    private static (string Left, string Right) Panels(Page page) => (Words(page, isLeft: true), Words(page, isLeft: false));

    private static string Words(Page page, bool isLeft) =>
        string.Join(' ', page.GetWords()
            .Where(word => word.BoundingBox.Left < page.Width / 2 == isLeft)
            .GroupBy(word => Math.Round(word.BoundingBox.Bottom / 4))
            .OrderByDescending(line => line.Key)
            .SelectMany(line => line.OrderBy(word => word.BoundingBox.Left))
            .Select(word => word.Text));

    private async Task<PdfDocument> RenderAsync(params PlugCard[] cards)
    {
        var templates = factory.Services.GetRequiredKeyedService<ICardTemplateService<PlugCardDocument>>(CardTemplateKeys.Plug);
        return PdfDocument.Open(await factory.Services.GetRequiredService<IPlugCardRenderer>().RenderAsync(
            new PlugCardDocument(HackingPlugTestData.CardTexts, cards), await templates.GetSourceAsync(Token), Token));
    }
}
