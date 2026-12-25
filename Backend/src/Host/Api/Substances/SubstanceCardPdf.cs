using System.Globalization;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Localization.Text;

namespace SciFiLarpNetwork.Backend.Api.Substances;

/// <summary>
/// Renders ingredient cards or substance cards, as the cards' kind says, with that card's current template and labels
/// in the request language.
/// </summary>
public static class SubstanceCardPdf
{
    /// <remarks>
    /// When rendering fails after a print, the copies already exist; sending the same print identifier again renders
    /// them without making more.
    /// </remarks>
    public static async Task<byte[]> RenderAsync(
        SubstanceCardSet cards,
        ISubstanceCardRenderer renderer,
        ICardTemplateService<SubstanceCardDocument> ingredientTemplates,
        ICardTemplateService<SubstanceCardDocument> substanceTemplates,
        IApplicationText text,
        CancellationToken cancellationToken)
    {
        var document = new SubstanceCardDocument(
            cards.Kind,
            CultureInfo.CurrentUICulture.TwoLetterISOLanguageName,
            SubstanceCardLabels.Localize(cards.Kind, text),
            SubstanceCardLabels.Roles(text),
            SubstanceCardLabels.UseModes(text),
            cards.Cards);
        var templates = cards.Kind == SubstanceCardKind.Ingredient ? ingredientTemplates : substanceTemplates;
        try
        {
            return await renderer.RenderAsync(document, await templates.GetSourceAsync(cancellationToken), cancellationToken);
        }
        catch (CardRenderingException)
        {
            throw SubstanceErrors.RenderingFailed();
        }
    }
}
