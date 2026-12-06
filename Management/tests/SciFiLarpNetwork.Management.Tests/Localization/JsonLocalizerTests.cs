using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.Tests.Localization;

public sealed class JsonLocalizerTests
{
    [Fact]
    public void TranslateReturnsEnglishWhenEnglishIsRequested()
    {
        var localizer = new JsonLocalizer();

        Assert.Equal("Connect", localizer.Translate("management.connect", "en"));
    }

    [Fact]
    public void TranslateReturnsItalianWhenItalianIsRequested()
    {
        var localizer = new JsonLocalizer();

        Assert.Equal("Connetti", localizer.Translate("management.connect", "it"));
    }

    [Fact]
    public void TranslateUsesEnglishForUnsupportedLocale()
    {
        var localizer = new JsonLocalizer();

        Assert.Equal("Connect", localizer.Translate("management.connect", "fr"));
    }

    [Fact]
    public void TranslateUsesGenericTextForUnknownKey()
    {
        var localizer = new JsonLocalizer();

        Assert.Equal("An unexpected error occurred.", localizer.Translate("missing.key", "en"));
    }

    [Theory]
    [InlineData("en", 0, "Print {0} new cards? Each card is a new copy with its own QR code.")]
    [InlineData("en", 1, "Print 1 new card? The card is a new copy with its own QR code.")]
    [InlineData("en", 2, "Print {0} new cards? Each card is a new copy with its own QR code.")]
    [InlineData("it", 0, "Stampare {0} nuovi cartellini? Ogni cartellino è una nuova copia con il proprio codice QR.")]
    [InlineData("it", 1, "Stampare 1 nuovo cartellino? Il cartellino è una nuova copia con il proprio codice QR.")]
    [InlineData("it", 2, "Stampare {0} nuovi cartellini? Ogni cartellino è una nuova copia con il proprio codice QR.")]
    [InlineData("it", 1_000_000, "Stampare {0} nuovi cartellini? Ogni cartellino è una nuova copia con il proprio codice QR.")]
    [InlineData("fr", 1, "Print 1 new card? The card is a new copy with its own QR code.")]
    public void TranslatePluralPicksTheFormForTheCount(string locale, long count, string expected)
    {
        var localizer = new JsonLocalizer();

        Assert.Equal(expected, localizer.TranslatePlural("items.confirmPrint", locale, count));
    }

    [Fact]
    public void TranslatePluralUsesGenericTextForUnknownKey()
    {
        var localizer = new JsonLocalizer();

        Assert.Equal("An unexpected error occurred.", localizer.TranslatePlural("missing.key", "it", 1));
    }

    [Fact]
    public void TranslateUsesEnglishFallbackForMissingItalianText()
    {
        var localizer = new JsonLocalizer();

        Assert.Equal("An unexpected error occurred.", localizer.Translate("missing.key", "it"));
    }
}
