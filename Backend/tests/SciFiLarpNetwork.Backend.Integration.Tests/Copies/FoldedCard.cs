using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Copies;

/// <summary>The text of the four panels of the only card in a PDF made to be printed on both sides and folded.</summary>
/// <param name="Back">The left half of the outside page.</param>
/// <param name="Front">The right half of the outside page.</param>
/// <param name="NamePage">The left half of the inside page.</param>
/// <param name="EffectPage">The right half of the inside page.</param>
internal sealed record FoldedCard(string Back, string Front, string NamePage, string EffectPage)
{
    public static async Task<FoldedCard> ReadAsync(HttpResponseMessage response)
    {
        using var pdf = PdfDocument.Open(
            await response.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        var (outside, inside) = (pdf.GetPage(1), pdf.GetPage(2));
        return new FoldedCard(Text(outside, isLeft: true), Text(outside, isLeft: false), Text(inside, isLeft: true),
            Text(inside, isLeft: false));
    }

    private static string Text(Page page, bool isLeft) =>
        string.Join(' ', page.GetWords()
            .Where(word => word.BoundingBox.Left < page.Width / 2 == isLeft)
            .Select(word => word.Text));
}
