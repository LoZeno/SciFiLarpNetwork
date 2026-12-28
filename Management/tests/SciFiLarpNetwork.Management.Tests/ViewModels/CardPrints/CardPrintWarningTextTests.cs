using SciFiLarpNetwork.Management.Localization;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.CardPrints;

public sealed class CardPrintWarningTextTests
{
    [Theory]
    [InlineData("events.accessCardsMayHaveChanged", "en", "The print did not finish: the connection was lost or the server had an error.")]
    [InlineData("hackingPlugs.cardsMayHaveChanged", "en", "The print did not finish: the connection was lost or the server had an error.")]
    [InlineData("events.accessCardsMayHaveChanged", "it", "La stampa non è terminata: la connessione si è interrotta o il server ha avuto un errore.")]
    [InlineData("hackingPlugs.cardsMayHaveChanged", "it", "La stampa non è terminata: la connessione si è interrotta o il server ha avuto un errore.")]
    public void WarningNamesBothCausesOfAnUnfinishedPrint(string key, string locale, string expected)
    {
        Assert.StartsWith(expected, new JsonLocalizer().Translate(key, locale), StringComparison.Ordinal);
    }
}
