using System.Text;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using UglyToad.PdfPig;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Copies;

/// <summary>Reads the code to type from a card, as a person does.</summary>
internal static class PrintedCodes
{
    private static readonly byte[] CodeTemplate =
        Encoding.UTF8.GetBytes("#let data = json(\"cards.json\")\n#data.cards.at(0).code");

    /// <summary>The code printed on the card with <paramref name="qrCode"/>.</summary>
    public static async Task<string> OfAsync(AdministratorAuthenticationFactory factory, string qrCode)
    {
        var card = new ItemCard("Tool", "Medkit", qrCode, null, null, null, null, IsArchived: false);
        using var pdf = PdfDocument.Open(await factory.Services.GetRequiredService<IItemCardRenderer>().RenderAsync(
            new ItemCardDocument("en", new Dictionary<string, string>(), [card]), CodeTemplate,
            TestContext.Current.CancellationToken));
        return Assert.Single(pdf.GetPage(1).GetWords()).Text;
    }
}
