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

    private static readonly string LongestText = string.Concat(Enumerable.Repeat("a red box\n", 400));

    private static readonly ItemCard Item =
        new("Tool", "Medkit", new string('0', 32), null, null, null, null, IsArchived: false);

    private static readonly SubstanceCard Substance = new("Serum", "Antidote", SubstanceRole.Medicine, new string('0', 32),
        SubstanceUseMode.Contact, null, null, 1, null, IsArchived: false);

    /// <summary>
    /// Texts without a place to break the line: one word, and words joined by non-breaking spaces. No other text on these
    /// cards has a W, so their letters can be told apart.
    /// </summary>
    public static TheoryData<string> UnbreakableTexts =>
    [
        new string('W', LongestName),
        string.Join('\u00A0', Enumerable.Repeat("WWWWWWW", LongestName / 8)),
        string.Join('\u202F', Enumerable.Repeat("WWWWWWW", LongestName / 8))
    ];

    /// <summary>
    /// Texts of several lines that need help to break: the ones above, and marks with spaces between them, because a line
    /// does not normally break at a space next to them. No other text on these cards has these marks.
    /// </summary>
    public static TheoryData<string> UnbreakableLines =>
    [
        .. UnbreakableTexts,
        string.Join(' ', Enumerable.Repeat('/', 150)),
        string.Join(' ', Enumerable.Repeat('.', 150)),
        string.Join(' ', Enumerable.Repeat('!', 150)),
        string.Join(' ', Enumerable.Repeat('(', 150)),
        string.Join(' ', Enumerable.Repeat('\u2014', 150))
    ];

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
    [Theory]
    [MemberData(nameof(UnbreakableTexts))]
    public async Task UnbreakableItemTypeStaysOnTheFront(string text)
    {
        using var pdf = await PrintAsync(Item with { ItemType = text });

        Assert.Equal(text.Count(letter => letter == text[0]), LettersOnPanel(pdf.GetPage(Outside), text[0], isLeft: false));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(UnbreakableTexts))]
    public async Task UnbreakableSubstanceTypeStaysOnTheEffectPage(string text)
    {
        using var pdf = await PrintAsync(Substance with { SubstanceType = text });

        Assert.Equal(text.Count(letter => letter == text[0]), LettersOnPanel(pdf.GetPage(Inside), text[0], isLeft: false));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(UnbreakableTexts))]
    public async Task UnbreakableItemNameStaysOnTheNamePage(string text)
    {
        using var pdf = await PrintAsync(Item with { Name = text });

        Assert.Equal(text.Count(letter => letter == text[0]), LettersOnPanel(pdf.GetPage(Inside), text[0], isLeft: true));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(UnbreakableTexts))]
    public async Task UnbreakableSubstanceNameStaysOnTheNamePage(string text)
    {
        using var pdf = await PrintAsync(Substance with { Name = text });

        Assert.Equal(text.Count(letter => letter == text[0]), LettersOnPanel(pdf.GetPage(Inside), text[0], isLeft: true));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(UnbreakableLines))]
    public async Task UnbreakableItemDescriptionStaysOnTheBack(string text)
    {
        using var pdf = await PrintAsync(Item with { Description = text });

        Assert.Equal(text.Count(letter => letter == text[0]), LettersOnPanel(pdf.GetPage(Outside), text[0], isLeft: true));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(UnbreakableLines))]
    public async Task UnbreakableItemEffectStaysOnTheEffectPage(string text)
    {
        using var pdf = await PrintAsync(Item with { Effect = text });

        Assert.Equal(text.Count(letter => letter == text[0]), LettersOnPanel(pdf.GetPage(Inside), text[0], isLeft: false));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(UnbreakableLines))]
    public async Task UnbreakableSubstanceDescriptionStaysOnTheBack(string text)
    {
        using var pdf = await PrintAsync(Substance with { Description = text });

        Assert.Equal(text.Count(letter => letter == text[0]), LettersOnPanel(pdf.GetPage(Outside), text[0], isLeft: true));
    }

    [Trait("Category", "Typst")]
    [Theory]
    [MemberData(nameof(UnbreakableLines))]
    public async Task UnbreakableSubstanceEffectStaysOnTheEffectPage(string text)
    {
        using var pdf = await PrintAsync(Substance with { Effect = text });

        Assert.Equal(text.Count(letter => letter == text[0]), LettersOnPanel(pdf.GetPage(Inside), text[0], isLeft: false));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task TabInItemDescriptionPrintsAsSpace()
    {
        using var pdf = await PrintAsync(Item with { Description = "red\tbox" });

        Assert.Equal(["box", "red"], WordsOnPanel(pdf.GetPage(Outside), isLeft: true, "box", "red"));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task TabInItemEffectPrintsAsSpace()
    {
        using var pdf = await PrintAsync(Item with { Effect = "red\tbox" });

        Assert.Equal(["box", "red"], WordsOnPanel(pdf.GetPage(Inside), isLeft: false, "box", "red"));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task TabInSubstanceDescriptionPrintsAsSpace()
    {
        using var pdf = await PrintAsync(Substance with { Description = "red\tbox" });

        Assert.Equal(["box", "red"], WordsOnPanel(pdf.GetPage(Outside), isLeft: true, "box", "red"));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task TabInSubstanceEffectPrintsAsSpace()
    {
        using var pdf = await PrintAsync(Substance with { Effect = "red\tbox" });

        Assert.Equal(["box", "red"], WordsOnPanel(pdf.GetPage(Inside), isLeft: false, "box", "red"));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task LongestDescriptionLeavesTheChargesOnTheBack()
    {
        using var pdf = await PrintAsync(Item with { Description = LongestText, Charges = 3 });

        Assert.Equal(["Charges:"], WordsOnPanel(pdf.GetPage(Outside), isLeft: true, "Charges:"));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task LongestEffectLeavesTheExpiryDateOnTheItemCard()
    {
        using var pdf = await PrintAsync(Item with { Effect = LongestText, ExpiresOn = new DateOnly(2027, 5, 1) });

        Assert.Equal(["Expires:"], WordsOnPanel(pdf.GetPage(Inside), isLeft: false, "Expires:"));
    }

    [Trait("Category", "Typst")]
    [Fact]
    public async Task LongestEffectLeavesTheEfficacyAndTheExpiryDateOnTheSubstanceCard()
    {
        using var pdf = await PrintAsync(Substance with { Effect = LongestText, ExpiresOn = new DateOnly(2027, 5, 1) });

        Assert.Equal(["Efficacy:", "Expires:"], WordsOnPanel(pdf.GetPage(Inside), isLeft: false, "Efficacy:", "Expires:"));
    }

    private static string[] WordsOnPanel(Page page, bool isLeft, params string[] wanted) =>
        [.. page.GetWords().Where(word => wanted.Contains(word.Text) && IsOnPanel(page, word.BoundingBox, isLeft))
            .Select(word => word.Text).Order(StringComparer.Ordinal)];

    /// <remarks>The PDF keeps a letter and the invisible line-break mark after it as one value.</remarks>
    private static int LettersOnPanel(Page page, char wanted, bool isLeft) =>
        page.Letters.Count(letter => letter.Value.StartsWith(wanted) && IsOnPanel(page, letter.BoundingBox, isLeft));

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
