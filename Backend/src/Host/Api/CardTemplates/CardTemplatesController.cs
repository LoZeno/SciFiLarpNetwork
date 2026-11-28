using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.CharacterCards;
using SciFiLarpNetwork.Backend.Api.Items;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.CardTemplates;

/// <summary>
/// Shows, downloads, uploads, previews, and resets the template of each card kind. Readers can see and download a
/// template; only administrators change or preview it. Each kind has its own template.
/// </summary>
[ApiController]
[Route("api/v1/card-templates")]
[Produces(SirenMediaTypes.Json)]
public sealed class CardTemplatesController(
    ICharacterCardTemplateService characterTemplates,
    IItemCardTemplateService itemTemplates,
    IApplicationText text) : ControllerBase
{
    public const string TemplateMediaType = "text/plain";
    private const string PdfMediaType = "application/pdf";
    private const string CharacterPath = CardTemplateResources.CharacterKind;
    private const string ItemPath = CardTemplateResources.ItemKind;

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<CardTemplateCollectionProperties>>> GetCardTemplates(
        CancellationToken cancellationToken) =>
        Ok(Resources.Collection(
        [
            (CardTemplateResources.CharacterKind, await characterTemplates.GetTemplateAsync(cancellationToken)),
            (CardTemplateResources.ItemKind, await itemTemplates.GetTemplateAsync(cancellationToken))
        ]));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(CharacterPath)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> GetCharacterCardTemplate(
        CancellationToken cancellationToken) =>
        GetAsync(CardTemplateResources.CharacterKind, characterTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(CharacterPath + "/source")]
    [Produces(TemplateMediaType)]
    public Task<IActionResult> DownloadCharacterCardTemplate(CancellationToken cancellationToken) =>
        DownloadAsync(CardTemplateResources.CharacterKind, characterTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut(CharacterPath)]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> UploadCharacterCardTemplate(
        [FromBody] CardTemplateUploadRequest request,
        CancellationToken cancellationToken) =>
        UploadAsync(CardTemplateResources.CharacterKind, characterTemplates, CharacterSample(), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(CharacterPath + "/preview")]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    [Produces(PdfMediaType)]
    public Task<IActionResult> PreviewCharacterCardTemplate(
        [FromBody] CardTemplatePreviewRequest request,
        CancellationToken cancellationToken) =>
        PreviewAsync(CardTemplateResources.CharacterKind, characterTemplates, CharacterSample(), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(CharacterPath + "/reset")]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> ResetCharacterCardTemplate(
        [FromBody] CardTemplateVersionRequest request,
        CancellationToken cancellationToken) =>
        ResetAsync(CardTemplateResources.CharacterKind, characterTemplates, request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(ItemPath)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> GetItemCardTemplate(
        CancellationToken cancellationToken) =>
        GetAsync(CardTemplateResources.ItemKind, itemTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(ItemPath + "/source")]
    [Produces(TemplateMediaType)]
    public Task<IActionResult> DownloadItemCardTemplate(CancellationToken cancellationToken) =>
        DownloadAsync(CardTemplateResources.ItemKind, itemTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut(ItemPath)]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> UploadItemCardTemplate(
        [FromBody] CardTemplateUploadRequest request,
        CancellationToken cancellationToken) =>
        UploadAsync(CardTemplateResources.ItemKind, itemTemplates, ItemSample(), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(ItemPath + "/preview")]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    [Produces(PdfMediaType)]
    public Task<IActionResult> PreviewItemCardTemplate(
        [FromBody] CardTemplatePreviewRequest request,
        CancellationToken cancellationToken) =>
        PreviewAsync(CardTemplateResources.ItemKind, itemTemplates, ItemSample(), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(ItemPath + "/reset")]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> ResetItemCardTemplate(
        [FromBody] CardTemplateVersionRequest request,
        CancellationToken cancellationToken) =>
        ResetAsync(CardTemplateResources.ItemKind, itemTemplates, request, cancellationToken);

    private static string TemplateFileName(string kind) => $"{kind}-cards.typ";

    private static string PreviewFileName(string kind) => $"{kind}-cards-preview.pdf";

    private async Task<ActionResult<SirenEntity<CardTemplateProperties>>> GetAsync<TDocument>(
        string kind,
        ICardTemplateService<TDocument> templates,
        CancellationToken cancellationToken) =>
        Ok(Resources.Template(kind, await templates.GetTemplateAsync(cancellationToken)));

    private async Task<IActionResult> DownloadAsync<TDocument>(
        string kind,
        ICardTemplateService<TDocument> templates,
        CancellationToken cancellationToken) =>
        File(await templates.GetSourceAsync(cancellationToken), $"{TemplateMediaType}; charset=utf-8", TemplateFileName(kind));

    private async Task<ActionResult<SirenEntity<CardTemplateProperties>>> UploadAsync<TDocument>(
        string kind,
        ICardTemplateService<TDocument> templates,
        TDocument sample,
        CardTemplateUploadRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return Ok(Resources.Template(kind, CardTemplateErrors.Unwrap(
                await templates.UploadAsync(request.Version, request.Content, sample, cancellationToken), text)));
        }
        catch (CardRenderingException)
        {
            throw CharacterCardErrors.RenderingFailed();
        }
    }

    private async Task<IActionResult> PreviewAsync<TDocument>(
        string kind,
        ICardTemplateService<TDocument> templates,
        TDocument sample,
        CardTemplatePreviewRequest request,
        CancellationToken cancellationToken)
    {
        try
        {
            return File(CardTemplateErrors.Unwrap(await templates.PreviewAsync(request.Content, sample, cancellationToken), text),
                PdfMediaType, PreviewFileName(kind));
        }
        catch (CardRenderingException)
        {
            throw CharacterCardErrors.RenderingFailed();
        }
    }

    private async Task<ActionResult<SirenEntity<CardTemplateProperties>>> ResetAsync<TDocument>(
        string kind,
        ICardTemplateService<TDocument> templates,
        CardTemplateVersionRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.Template(kind, CardTemplateErrors.Unwrap(await templates.ResetAsync(request.Version, cancellationToken), text)));

    private CharacterCardDocument CharacterSample() =>
        new(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, CharacterCardLabels.Localize(text), SampleCharacterCards.Cards);

    private ItemCardDocument ItemSample() =>
        new(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, ItemCardLabels.Localize(text), SampleItemCards.Cards);

    private CardTemplateResources Resources =>
        new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));
}
