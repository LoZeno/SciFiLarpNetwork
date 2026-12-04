using System.Globalization;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Localization.Text;

namespace SciFiLarpNetwork.Backend.Api.Items;

/// <summary>Renders item cards with the current item-card template and labels in the request language.</summary>
public static class ItemCardPdf
{
    /// <remarks>
    /// When rendering fails after a print, the copies already exist; sending the same print identifier again renders
    /// them without making more.
    /// </remarks>
    public static async Task<byte[]> RenderAsync(
        ItemCardSet cards,
        IItemCardRenderer renderer,
        ICardTemplateService<ItemCardDocument> templates,
        IApplicationText text,
        CancellationToken cancellationToken)
    {
        var document = new ItemCardDocument(
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
            ItemCardLabels.Localize(text),
            cards.Cards);
        try
        {
            return await renderer.RenderAsync(document, await templates.GetSourceAsync(cancellationToken), cancellationToken);
        }
        catch (CardRenderingException)
        {
            throw ItemErrors.RenderingFailed();
        }
    }
}
