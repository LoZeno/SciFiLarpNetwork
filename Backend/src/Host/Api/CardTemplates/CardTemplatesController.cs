using System.Globalization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Api.AccessCards;
using SciFiLarpNetwork.Backend.Api.CharacterCards;
using SciFiLarpNetwork.Backend.Api.Datapads;
using SciFiLarpNetwork.Backend.Api.HackingPlugs;
using SciFiLarpNetwork.Backend.Api.Items;
using SciFiLarpNetwork.Backend.Api.Substances;
using SciFiLarpNetwork.Backend.Application.AccessCards;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.CharacterCards;
using SciFiLarpNetwork.Backend.Application.Datapads;
using SciFiLarpNetwork.Backend.Application.HackingPlugs.PlugCards;
using SciFiLarpNetwork.Backend.Application.Items;
using SciFiLarpNetwork.Backend.Application.Substances;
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
    [FromKeyedServices(CardTemplateKeys.Character)] ICardTemplateService<CharacterCardDocument> characterTemplates,
    [FromKeyedServices(CardTemplateKeys.Item)] ICardTemplateService<ItemCardDocument> itemTemplates,
    [FromKeyedServices(CardTemplateKeys.Ingredient)] ICardTemplateService<SubstanceCardDocument> ingredientTemplates,
    [FromKeyedServices(CardTemplateKeys.Substance)] ICardTemplateService<SubstanceCardDocument> substanceTemplates,
    [FromKeyedServices(CardTemplateKeys.Datapad)] ICardTemplateService<DatapadCardDocument> datapadTemplates,
    [FromKeyedServices(CardTemplateKeys.Access)] ICardTemplateService<AccessCardDocument> accessTemplates,
    [FromKeyedServices(CardTemplateKeys.Plug)] ICardTemplateService<PlugCardDocument> plugTemplates,
    IApplicationText text) : ControllerBase
{
    public const string TemplateMediaType = "text/plain";
    private const string PdfMediaType = "application/pdf";
    private const string CharacterPath = CardTemplateResources.CharacterKind;
    private const string ItemPath = CardTemplateResources.ItemKind;
    private const string IngredientPath = CardTemplateResources.IngredientKind;
    private const string SubstancePath = CardTemplateResources.SubstanceKind;
    private const string DatapadPath = CardTemplateResources.DatapadKind;
    private const string AccessPath = CardTemplateResources.AccessKind;
    private const string PlugPath = CardTemplateResources.PlugKind;

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<CardTemplateCollectionProperties>>> GetCardTemplates(
        CancellationToken cancellationToken) =>
        Ok(Resources.Collection(
        [
            (CardTemplateResources.CharacterKind, await characterTemplates.GetTemplateAsync(cancellationToken)),
            (CardTemplateResources.ItemKind, await itemTemplates.GetTemplateAsync(cancellationToken)),
            (CardTemplateResources.IngredientKind, await ingredientTemplates.GetTemplateAsync(cancellationToken)),
            (CardTemplateResources.SubstanceKind, await substanceTemplates.GetTemplateAsync(cancellationToken)),
            (CardTemplateResources.DatapadKind, await datapadTemplates.GetTemplateAsync(cancellationToken)),
            (CardTemplateResources.AccessKind, await accessTemplates.GetTemplateAsync(cancellationToken)),
            (CardTemplateResources.PlugKind, await plugTemplates.GetTemplateAsync(cancellationToken))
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

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(IngredientPath)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> GetIngredientCardTemplate(
        CancellationToken cancellationToken) =>
        GetAsync(CardTemplateResources.IngredientKind, ingredientTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(IngredientPath + "/source")]
    [Produces(TemplateMediaType)]
    public Task<IActionResult> DownloadIngredientCardTemplate(CancellationToken cancellationToken) =>
        DownloadAsync(CardTemplateResources.IngredientKind, ingredientTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut(IngredientPath)]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> UploadIngredientCardTemplate(
        [FromBody] CardTemplateUploadRequest request,
        CancellationToken cancellationToken) =>
        UploadAsync(CardTemplateResources.IngredientKind, ingredientTemplates,
            SubstanceSample(SubstanceCardKind.Ingredient, SampleIngredientCards.Cards), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(IngredientPath + "/preview")]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    [Produces(PdfMediaType)]
    public Task<IActionResult> PreviewIngredientCardTemplate(
        [FromBody] CardTemplatePreviewRequest request,
        CancellationToken cancellationToken) =>
        PreviewAsync(CardTemplateResources.IngredientKind, ingredientTemplates,
            SubstanceSample(SubstanceCardKind.Ingredient, SampleIngredientCards.Cards), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(IngredientPath + "/reset")]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> ResetIngredientCardTemplate(
        [FromBody] CardTemplateVersionRequest request,
        CancellationToken cancellationToken) =>
        ResetAsync(CardTemplateResources.IngredientKind, ingredientTemplates, request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(SubstancePath)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> GetSubstanceCardTemplate(
        CancellationToken cancellationToken) =>
        GetAsync(CardTemplateResources.SubstanceKind, substanceTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(SubstancePath + "/source")]
    [Produces(TemplateMediaType)]
    public Task<IActionResult> DownloadSubstanceCardTemplate(CancellationToken cancellationToken) =>
        DownloadAsync(CardTemplateResources.SubstanceKind, substanceTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut(SubstancePath)]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> UploadSubstanceCardTemplate(
        [FromBody] CardTemplateUploadRequest request,
        CancellationToken cancellationToken) =>
        UploadAsync(CardTemplateResources.SubstanceKind, substanceTemplates,
            SubstanceSample(SubstanceCardKind.Substance, SampleSubstanceCards.Cards), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(SubstancePath + "/preview")]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    [Produces(PdfMediaType)]
    public Task<IActionResult> PreviewSubstanceCardTemplate(
        [FromBody] CardTemplatePreviewRequest request,
        CancellationToken cancellationToken) =>
        PreviewAsync(CardTemplateResources.SubstanceKind, substanceTemplates,
            SubstanceSample(SubstanceCardKind.Substance, SampleSubstanceCards.Cards), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(SubstancePath + "/reset")]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> ResetSubstanceCardTemplate(
        [FromBody] CardTemplateVersionRequest request,
        CancellationToken cancellationToken) =>
        ResetAsync(CardTemplateResources.SubstanceKind, substanceTemplates, request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(DatapadPath)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> GetDatapadCardTemplate(
        CancellationToken cancellationToken) =>
        GetAsync(CardTemplateResources.DatapadKind, datapadTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(DatapadPath + "/source")]
    [Produces(TemplateMediaType)]
    public Task<IActionResult> DownloadDatapadCardTemplate(CancellationToken cancellationToken) =>
        DownloadAsync(CardTemplateResources.DatapadKind, datapadTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut(DatapadPath)]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> UploadDatapadCardTemplate(
        [FromBody] CardTemplateUploadRequest request,
        CancellationToken cancellationToken) =>
        UploadAsync(CardTemplateResources.DatapadKind, datapadTemplates, DatapadSample(), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(DatapadPath + "/preview")]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    [Produces(PdfMediaType)]
    public Task<IActionResult> PreviewDatapadCardTemplate(
        [FromBody] CardTemplatePreviewRequest request,
        CancellationToken cancellationToken) =>
        PreviewAsync(CardTemplateResources.DatapadKind, datapadTemplates, DatapadSample(), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(DatapadPath + "/reset")]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> ResetDatapadCardTemplate(
        [FromBody] CardTemplateVersionRequest request,
        CancellationToken cancellationToken) =>
        ResetAsync(CardTemplateResources.DatapadKind, datapadTemplates, request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(AccessPath)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> GetAccessCardTemplate(
        CancellationToken cancellationToken) =>
        GetAsync(CardTemplateResources.AccessKind, accessTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(AccessPath + "/source")]
    [Produces(TemplateMediaType)]
    public Task<IActionResult> DownloadAccessCardTemplate(CancellationToken cancellationToken) =>
        DownloadAsync(CardTemplateResources.AccessKind, accessTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut(AccessPath)]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> UploadAccessCardTemplate(
        [FromBody] CardTemplateUploadRequest request,
        CancellationToken cancellationToken) =>
        UploadAsync(CardTemplateResources.AccessKind, accessTemplates, AccessSample(), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(AccessPath + "/preview")]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    [Produces(PdfMediaType)]
    public Task<IActionResult> PreviewAccessCardTemplate(
        [FromBody] CardTemplatePreviewRequest request,
        CancellationToken cancellationToken) =>
        PreviewAsync(CardTemplateResources.AccessKind, accessTemplates, AccessSample(), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(AccessPath + "/reset")]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> ResetAccessCardTemplate(
        [FromBody] CardTemplateVersionRequest request,
        CancellationToken cancellationToken) =>
        ResetAsync(CardTemplateResources.AccessKind, accessTemplates, request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(PlugPath)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> GetPlugCardTemplate(
        CancellationToken cancellationToken) =>
        GetAsync(CardTemplateResources.PlugKind, plugTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet(PlugPath + "/source")]
    [Produces(TemplateMediaType)]
    public Task<IActionResult> DownloadPlugCardTemplate(CancellationToken cancellationToken) =>
        DownloadAsync(CardTemplateResources.PlugKind, plugTemplates, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPut(PlugPath)]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> UploadPlugCardTemplate(
        [FromBody] CardTemplateUploadRequest request,
        CancellationToken cancellationToken) =>
        UploadAsync(CardTemplateResources.PlugKind, plugTemplates, PlugSample(), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(PlugPath + "/preview")]
    [RequestSizeLimit(CardTemplateLimits.MaximumRequestBytes)]
    [Produces(PdfMediaType)]
    public Task<IActionResult> PreviewPlugCardTemplate(
        [FromBody] CardTemplatePreviewRequest request,
        CancellationToken cancellationToken) =>
        PreviewAsync(CardTemplateResources.PlugKind, plugTemplates, PlugSample(), request, cancellationToken);

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost(PlugPath + "/reset")]
    public Task<ActionResult<SirenEntity<CardTemplateProperties>>> ResetPlugCardTemplate(
        [FromBody] CardTemplateVersionRequest request,
        CancellationToken cancellationToken) =>
        ResetAsync(CardTemplateResources.PlugKind, plugTemplates, request, cancellationToken);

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

    private SubstanceCardDocument SubstanceSample(SubstanceCardKind kind, IReadOnlyList<SubstanceCard> cards) =>
        new(kind, CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, SubstanceCardLabels.Localize(kind, text),
            SubstanceCardLabels.Roles(text), SubstanceCardLabels.UseModes(text), cards);

    private DatapadCardDocument DatapadSample() =>
        new(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, DatapadCardLabels.Localize(text), SampleDatapadCards.Cards);

    private AccessCardDocument AccessSample() =>
        new(CultureInfo.CurrentUICulture.TwoLetterISOLanguageName, AccessCardLabels.Localize(text), SampleAccessCards.Cards);

    private PlugCardDocument PlugSample() => new(HackingPlugCardLabels.Localize(text), SamplePlugCards.Cards);

    private CardTemplateResources Resources =>
        new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));
}
