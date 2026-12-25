using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Api.Substances;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.CardTemplates;
using SciFiLarpNetwork.Backend.Application.Substances;
using SciFiLarpNetwork.Backend.Application.Workbenches;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.WorkbenchProducts;

/// <summary>
/// The products characters made at the workbenches (WEBFORM-23). Readers see them; only administrators print, hand over
/// and cancel.
/// </summary>
[ApiController]
[Route("api/v1/workbench-products")]
[Produces(SirenMediaTypes.Json)]
public sealed class WorkbenchProductsController(IWorkbenchProductService products, IApplicationText text) : ControllerBase
{
    private WorkbenchProductResources Resources =>
        new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));

    /// <summary>The write policy lets only administrator accounts in, and their tokens always name the account.</summary>
    private Guid AdministratorId => Guid.Parse(User.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <param name="all">Lists every product instead of the waiting ones only.</param>
    /// <param name="pickupCode">Finds the one product to collect with this code, whatever <paramref name="all"/> says.</param>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<WorkbenchProductCollectionProperties>>> GetProducts(
        [FromQuery] bool all = false,
        [FromQuery] string? pickupCode = null,
        [FromQuery, Range(1, int.MaxValue)] int page = 1,
        CancellationToken cancellationToken = default)
    {
        var query = new WorkbenchProductQuery(all, pickupCode, page);
        return Ok(Resources.Products(await products.GetProductsAsync(query, cancellationToken), query));
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet("{productId:guid}")]
    public async Task<ActionResult<SirenEntity<WorkbenchProductSummary>>> GetProduct(Guid productId,
        CancellationToken cancellationToken) =>
        await products.GetProductAsync(productId, cancellationToken) is { } product
            ? Ok(Resources.Product(product))
            : throw WorkbenchProductErrors.ToApiException(WorkbenchProductOutcome.NotFound);

    /// <summary>
    /// Prints one card for each waiting product. The same print identifier with the same products returns the same cards.
    /// </summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("print")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, SubstanceCardsController.PdfMediaType)]
    public async Task<IActionResult> Print(
        [FromBody] WorkbenchProductPrintRequest request,
        [FromServices] ISubstancePrintService printService,
        [FromServices] ISubstanceCardRenderer renderer,
        [FromKeyedServices(CardTemplateKeys.Ingredient)] ICardTemplateService<SubstanceCardDocument> ingredientTemplates,
        [FromKeyedServices(CardTemplateKeys.Substance)] ICardTemplateService<SubstanceCardDocument> substanceTemplates,
        CancellationToken cancellationToken)
    {
        var cards = SubstanceErrors.Unwrap(
            await printService.PrintProductsAsync(request.PrintId, request.ProductIds, cancellationToken));
        return File(
            await SubstanceCardPdf.RenderAsync(cards, renderer, ingredientTemplates, substanceTemplates, text, cancellationToken),
            SubstanceCardsController.PdfMediaType,
            SubstanceCardsController.SubstanceFileName);
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{productId:guid}/hand-over")]
    public async Task<ActionResult<SirenEntity<WorkbenchProductSummary>>> HandOver(
        Guid productId,
        [FromBody] WorkbenchProductHandOverRequest request,
        CancellationToken cancellationToken) =>
        Changed(await products.HandOverAsync(
            AdministratorId, request.RequestId, productId, request.PickupCode, cancellationToken));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("{productId:guid}/cancel")]
    public async Task<ActionResult<SirenEntity<WorkbenchProductSummary>>> Cancel(
        Guid productId,
        [FromBody] WorkbenchProductCancelRequest request,
        CancellationToken cancellationToken) =>
        Changed(await products.CancelAsync(
            AdministratorId, request.RequestId, productId, request.SawPrinted, cancellationToken));

    /// <summary>
    /// Closes the client request id of a hand-over or cancellation whose answer was lost, so a late copy of it can no
    /// longer succeed.
    /// </summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("closed-requests")]
    public async Task<ActionResult<SirenEntity<ClosedWorkbenchProductRequestProperties>>> CloseRequest(
        [FromBody] WorkbenchProductRequestCloseRequest request,
        CancellationToken cancellationToken) =>
        request.RequestId == Guid.Empty
            ? throw WorkbenchProductErrors.ToApiException(WorkbenchProductOutcome.InvalidRequestId)
            : Ok(Resources.ClosedRequest(
                await products.CloseRequestAsync(AdministratorId, request.Action, request.RequestId, cancellationToken)));

    private OkObjectResult Changed(WorkbenchProductResult result) =>
        result.Product is { } product
            ? Ok(Resources.Product(product))
            : throw WorkbenchProductErrors.ToApiException(result.Outcome);
}
