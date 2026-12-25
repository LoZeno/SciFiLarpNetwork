using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Domain.Substances;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;

namespace SciFiLarpNetwork.Backend.Tests.Integration.CardTemplates;

/// <summary>Extreme but allowed texts stay on their own panel of the default folded cards.</summary>
[Collection("CardTemplates database")]
public sealed class DefaultCardFitTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const int LongestName = 64;
    private const int CardsPerPage = 4;
    private const int Outside = 1;
    private const int Inside = 2;

    /// <summary>No other text on these cards has a W, so its letters can be told apart.</summary>
    private static readonly string LongestWord = new('W', LongestName);

    private static readonly ItemCard Item =
        new("Tool", "Medkit", new string('0', 32), null, null, null, null, IsArchived: false);

    private static readonly SubstanceCard Substance = new("Serum", "Antidote", SubstanceRole.Medicine, new string('0', 32),
        SubstanceUseMode.Contact, null, null, 1, null, IsArchived: false);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData("")]
    [InlineData("\u200B")]
    public async Task ItemTypeWithoutVisibleTextStillPrints(string itemType)
    {
        using var pdf = await PrintAsync(Item with { ItemType = itemType });

        Assert.Equal(2, pdf.NumberOfPages);
    }

    [Trait("Category", "Typst")]
    [Theory]
    [InlineData("")]
    [InlineData("\u200B")]
    public async Task SubstanceTypeWithoutVisibleTextStillPrints(string substanceType)
    {
        using var pdf = await PrintAsync(Substance with { SubstanceType = substanceType });

        Assert.Equal(2, pdf.NumberOfPages);
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task LongestOneWordItemTypeStaysOnTheFront()
    {
        using var pdf = await PrintAsync(Item with { ItemType = LongestWord });

        Assert.Equal(LongestName, LongWordLettersOnPanel(pdf.GetPage(Outside), isLeft: false));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task LongestOneWordSubstanceTypeStaysOnTheEffectPage()
    {
        using var pdf = await PrintAsync(Substance with { SubstanceType = LongestWord });

        Assert.Equal(LongestName, LongWordLettersOnPanel(pdf.GetPage(Inside), isLeft: false));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task LongestOneWordItemNameStaysOnTheNamePage()
    {
        using var pdf = await PrintAsync(Item with { Name = LongestWord });

        Assert.Equal(LongestName, LongWordLettersOnPanel(pdf.GetPage(Inside), isLeft: true));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task LongestOneWordSubstanceNameStaysOnTheNamePage()
    {
        using var pdf = await PrintAsync(Substance with { Name = LongestWord });

        Assert.Equal(LongestName, LongWordLettersOnPanel(pdf.GetPage(Inside), isLeft: true));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task LongestDescriptionLeavesTheChargesOnTheBack()
    {
        var description = string.Concat(Enumerable.Repeat("a red box. ", 400))[..4000];

        using var pdf = await PrintAsync(Item with { Description = description, Charges = 3 });

        var page = pdf.GetPage(Outside);
        Assert.Single(page.GetWords(), word => word.Text == "Charges:" && IsOnPanel(page, word.BoundingBox, isLeft: true));
    }

    private static int LongWordLettersOnPanel(Page page, bool isLeft) =>
        page.Letters.Count(letter => letter.Value == "W" && IsOnPanel(page, letter.BoundingBox, isLeft));

    private static bool IsOnPanel(Page page, PdfRectangle box, bool isLeft)
    {
        var fold = page.Width / 2;
        var cardBottom = page.Height - page.Height / CardsPerPage;
        return box.Left >= (isLeft ? 0 : fold) && box.Right <= (isLeft ? fold : page.Width) && box.Bottom >= cardBottom;
    }

    private async Task<PdfDocument> PrintAsync(ItemCard card)
    {
        var labels = Labels("documentTitle", "code", "type", "description", "effect", "charges", "expires");
        var document = new ItemCardDocument("en", labels, [card]);
        return PdfDocument.Open(await factory.Services.GetRequiredService<IItemCardRenderer>()
            .RenderAsync(document, await DefaultTemplateAsync<ItemCardDocument>(CardTemplateKeys.Item), Token));
    }

    private async Task<PdfDocument> PrintAsync(SubstanceCard card)
    {
        var labels = Labels("documentTitle", "substance", "code", "useMode", "type", "description", "effect", "efficacy", "expires");
        var document = new SubstanceCardDocument(SubstanceCardKind.Substance, "en", labels,
            new Dictionary<SubstanceRole, string>(), new Dictionary<SubstanceUseMode, string>(), [card]);
        return PdfDocument.Open(await factory.Services.GetRequiredService<ISubstanceCardRenderer>()
            .RenderAsync(document, await DefaultTemplateAsync<SubstanceCardDocument>(CardTemplateKeys.Substance), Token));
    }

    private Task<byte[]> DefaultTemplateAsync<TDocument>(string kind) =>
        factory.Services.GetRequiredKeyedService<ICardTemplateService<TDocument>>(kind).GetSourceAsync(Token);

    private static Dictionary<string, string> Labels(params string[] names) =>
        names.ToDictionary(name => name, name => $"{char.ToUpperInvariant(name[0])}{name[1..]}");
}
