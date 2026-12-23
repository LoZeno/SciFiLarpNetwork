using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.ContentBodies;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.Contacts;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <summary>
/// The contacts of the signed-in character's inbox on the signed-in network (WEBFORM-34). The character and the network
/// come from the character session only. No answer tells whether a contact's address exists.
/// </summary>
[ApiController]
[Route("api/v1/device/contacts")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
public sealed class ContactsController(
    IContactListService contacts,
    IContactCommandService commands,
    IApplicationText text) : ControllerBase
{
    private ContactResources Resources => new(text, Request.PathBase);

    private ContactOwner Owner
    {
        get
        {
            var current = HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>();
            return new ContactOwner(current.Session.CharacterId, current.Network.NetworkId);
        }
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<ContactCollectionProperties>>> GetContacts(CancellationToken cancellationToken)
    {
        var result = await contacts.GetContactsAsync(Owner, cancellationToken);
        return result.Value is { } list ? Ok(Resources.List(list)) : Refused(result.Outcome);
    }

    [HttpGet("{contactId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<ContactProperties>>> GetContact(
        Guid contactId,
        CancellationToken cancellationToken)
    {
        var result = await contacts.GetContactAsync(Owner, contactId, cancellationToken);
        return result.Value is { } contact ? Ok(Resources.Details(contact)) : Refused(result.Outcome);
    }

    [HttpPost]
    public async Task<ActionResult<SirenEntity<SavedContactProperties>>> AddContact(
        [FromBody] ContactAddRequest request,
        CancellationToken cancellationToken)
    {
        var result = await commands.AddAsync(Owner, request.RequestId, request.ToContact(), cancellationToken);
        return result.Value is { } saved
            ? Created(Resources.ContactPath(saved.ContactId), Resources.Saved(saved))
            : Refused(result.Outcome);
    }

    /// <summary><b>Add to contacts</b>: the sender's inbox comes from the received message, never from the request.</summary>
    [HttpPost("from-messages")]
    public async Task<ActionResult<SirenEntity<SavedContactProperties>>> AddContactFromMessage(
        [FromBody] ContactFromMessageRequest request,
        CancellationToken cancellationToken)
    {
        var result = await commands.AddFromMessageAsync(Owner, request.RequestId, request.ToContact(), cancellationToken);
        return result is { Outcome: ContactOutcome.Succeeded, Value: { } saved }
            ? Created(Resources.ContactPath(saved.ContactId), Resources.Saved(saved))
            : Refused(result);
    }

    /// <summary>Links a contact added by hand to the sender of a received message, keeping its name and notes.</summary>
    [HttpPost("{contactId:guid}/link")]
    public async Task<ActionResult<SirenEntity<SavedContactProperties>>> LinkContact(
        Guid contactId,
        [FromBody] ContactLinkRequest request,
        CancellationToken cancellationToken)
    {
        var result = await commands.LinkAsync(Owner, request.RequestId,
            new ContactLink(contactId, request.Version, request.MessageId), cancellationToken);
        return result.Value is { } saved ? Ok(Resources.Saved(saved)) : Refused(result.Outcome);
    }

    [HttpPut("{contactId:guid}")]
    public async Task<ActionResult<SirenEntity<SavedContactProperties>>> EditContact(
        Guid contactId,
        [FromBody] ContactEditRequest request,
        CancellationToken cancellationToken)
    {
        var result = await commands.EditAsync(Owner, request.RequestId, contactId, request.ToEdit(), cancellationToken);
        return result.Value is { } saved ? Ok(Resources.Saved(saved)) : Refused(result.Outcome);
    }

    [HttpDelete("{contactId:guid}")]
    public async Task<ActionResult<SirenEntity<SavedContactProperties>>> RemoveContact(
        Guid contactId,
        [FromBody] ContactRemoveRequest request,
        CancellationToken cancellationToken)
    {
        var result = await commands.RemoveAsync(Owner, request.RequestId, contactId, request.Version, cancellationToken);
        return result.Value is { } removed ? Ok(Resources.Removed(removed)) : Refused(result.Outcome);
    }

    /// <summary>Settles a request whose answer never arrived, so the client can safely go on with a new one.</summary>
    [HttpPost("closed-requests")]
    public async Task<ActionResult<SirenEntity<ClosedContactRequestProperties>>> CloseRequest(
        [FromBody] ContactRequestCloseRequest request,
        CancellationToken cancellationToken)
    {
        var result = await commands.CloseRequestAsync(Owner, request.Action, request.RequestId, cancellationToken);
        return result.Value is { } closed ? Ok(Resources.Closed(request.Action, closed)) : Refused(result.Outcome);
    }

    /// <summary>Shows the notes being written. Saves nothing.</summary>
    [HttpPost("notes-preview")]
    public async Task<ActionResult<SirenEntity<ContentPreviewProperties>>> PreviewNotes(
        [FromBody] ContactNotesPreviewRequest request,
        CancellationToken cancellationToken)
    {
        var result = await contacts.PreviewNotesAsync(Owner, request.Text, cancellationToken);
        return result.Value is { } blocks ? Ok(Resources.Preview(blocks)) : Refused(result.Outcome);
    }

    private ObjectResult Refused(ContactOutcome outcome) =>
        DeviceErrorResults.Create(HttpContext, ContactErrors.ToApiException(outcome));

    private ObjectResult Refused(ContactResult<SavedContact> result) =>
        DeviceErrorResults.Create(HttpContext, ContactErrors.ToApiException(result));
}
