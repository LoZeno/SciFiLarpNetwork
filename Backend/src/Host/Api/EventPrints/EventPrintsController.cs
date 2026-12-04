using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Application.Administration;
using SciFiLarpNetwork.Backend.Application.EventPrints;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.EventPrints;

/// <summary>
/// An event's print list. Each print or preview request makes one PDF: one part of one group, printed by the group's
/// catalog on its own card. Printing makes copies, so it is for administrators; a preview saves nothing.
/// </summary>
[ApiController]
[Route("api/v1/events/{eventId:guid}/print-list")]
[Produces(SirenMediaTypes.Json)]
public sealed class EventPrintsController(
    IEventPrintListService printList,
    IEventPrintPartService parts,
    EventPrintCatalogs catalogs,
    IApplicationText text) : ControllerBase
{
    public const string PdfMediaType = "application/pdf";

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpGet]
    public async Task<ActionResult<SirenEntity<EventPrintListSummary>>> GetPrintList(Guid eventId,
        CancellationToken cancellationToken) =>
        Ok(Resources.PrintList(await printList.GetPrintListAsync(eventId, cancellationToken)
                               ?? throw EventPrintErrors.ToApiException(EventPrintOutcome.NotFound)));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost]
    public async Task<ActionResult<SirenEntity<EventPrintListSummary>>> SetEntry(
        Guid eventId,
        [FromBody] EventPrintEntryRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.PrintList(EventPrintErrors.Unwrap(await printList.SetEntryAsync(
            eventId, request.Kind, request.SubjectId, request.Copies, cancellationToken))));

    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("remove")]
    public async Task<ActionResult<SirenEntity<EventPrintListSummary>>> RemoveEntry(
        Guid eventId,
        [FromBody] EventPrintEntryRemoveRequest request,
        CancellationToken cancellationToken) =>
        Ok(Resources.PrintList(EventPrintErrors.Unwrap(await printList.RemoveEntryAsync(
            eventId, request.Kind, request.SubjectId, cancellationToken))));

    /// <summary>
    /// Prints one part of one group with new copies. The part's print identifier is made from the run, so sending the
    /// same part of the same run again returns the copies already made.
    /// </summary>
    [Authorize(Policy = AdministratorAuthorizationPolicies.Write)]
    [HttpPost("print")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, PdfMediaType)]
    public async Task<IActionResult> Print(Guid eventId, [FromBody] EventPrintPartRequest request,
        CancellationToken cancellationToken)
    {
        if (request.RunId is null)
        {
            throw EventPrintErrors.ToApiException(EventPrintOutcome.InvalidRunId);
        }

        var part = EventPrintErrors.Unwrap(
            await parts.GetPartAsync(eventId, request.Group, request.Part, request.Fingerprint, request.RunId, cancellationToken));
        return File(await catalogs.PrintAsync(part, cancellationToken), PdfMediaType, FileName(part));
    }

    [Authorize(Policy = AdministratorAuthorizationPolicies.Read)]
    [HttpPost("preview")]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK, PdfMediaType)]
    public async Task<IActionResult> Preview(Guid eventId, [FromBody] EventPrintPartRequest request,
        CancellationToken cancellationToken)
    {
        var part = EventPrintErrors.Unwrap(
            await parts.GetPartAsync(eventId, request.Group, request.Part, request.Fingerprint, null, cancellationToken));
        return File(await catalogs.PreviewAsync(part, cancellationToken), PdfMediaType, FileName(part));
    }

    private static string FileName(EventPrintPart part) =>
        FormattableString.Invariant($"{part.Group.ToString().ToLowerInvariant()}-{part.Part}.pdf");

    private EventPrintResources Resources =>
        new(text, Request.PathBase, User.IsInRole(AdministratorRoles.Administrator));
}
