using System.Globalization;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Localization.Text;

namespace SciFiLarpNetwork.Backend.Api.Datapads;

/// <summary>Renders datapad cards with the current datapad-card template and labels in the request language.</summary>
public static class DatapadCardPdf
{
    /// <remarks>
    /// When rendering fails after a print, the copies already exist; sending the same print identifier again renders
    /// them without making more.
    /// </remarks>
    public static async Task<byte[]> RenderAsync(
        IReadOnlyList<DatapadCard> cards,
        IDatapadCardRenderer renderer,
        ICardTemplateService<DatapadCardDocument> templates,
        IApplicationText text,
        CancellationToken cancellationToken)
    {
        var document = new DatapadCardDocument(
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
            DatapadCardLabels.Localize(text),
            cards);
        try
        {
            return await renderer.RenderAsync(document, await templates.GetSourceAsync(cancellationToken), cancellationToken);
        }
        catch (CardRenderingException)
        {
            throw DatapadErrors.RenderingFailed();
        }
    }
}
