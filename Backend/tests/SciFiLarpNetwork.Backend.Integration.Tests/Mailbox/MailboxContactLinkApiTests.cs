using System.Net;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Contacts;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Mailbox;

/// <summary>Add to contacts, contacts that follow an inbox, and sending to picked contacts (WEBFORM-33, WEBFORM-34).</summary>
[Collection("Mailbox database")]
public sealed class MailboxContactLinkApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly string[] KiraAddress = ["#kira@public"];
    private static readonly string[] JonAddress = ["#jon@public"];

    private readonly MailboxTestData data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task AddedContactShowsTheSenderAddressAndFollowsARename()
    {
        var (kira, vex, message) = await ReceivedAsync();
        var contact = await data.AddedFromMessageAsync(vex, message);

        var before = await data.ContactAsync(vex, contact.ContactId);
        await data.Characters.ChangeInboxAsync(kira, "shade", isOpen: true);
        var after = await data.ContactAsync(vex, contact.ContactId);

        Assert.Equal(("#kira@public", "#shade@public", true), (before.Address, after.Address, after.LinkVersion is not null));
    }

    [Fact]
    public async Task AddedContactKeepsTheGivenNameAndNotes()
    {
        var (_, vex, message) = await ReceivedAsync();
        using var response = await data.AddFromMessageAsync(vex, message, "Shadow", "Owes me.");
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);

        var contact = Assert.Single(await data.Characters.ListAsync(vex));

        Assert.Equal(new ContactSnapshot("Shadow", "#kira@public", "Owes me."), contact);
    }

    [Fact]
    public async Task TypedAddressDropsTheLinkAndMessagesGoThere()
    {
        var (kira, vex, message) = await ReceivedAsync();
        var jon = await data.Characters.SignedInAsync("Jon", "jon");
        var contact = await data.AddedFromMessageAsync(vex, message);
        using var edited = await data.Characters.EditAsync(vex, contact, "Shadow", "#jon@public");
        var saved = await ContactsTestData.SavedAsync(edited);

        var shown = await data.ContactAsync(vex, saved.ContactId);

        using var sent = await data.SendToAsync(vex, new { addresses = new[] { shown.Address } });

        Assert.Equal(
            ((long?)null, HttpStatusCode.Created, 1, 0),
            (shown.LinkVersion, sent.StatusCode,
                await data.ReceivedCountAsync(jon), await data.ReceivedCountAsync(kira)));
    }

    [Fact]
    public async Task EditOfTheNameAfterARenameKeepsTheLink()
    {
        var (kira, vex, message) = await ReceivedAsync();
        var contact = await data.AddedFromMessageAsync(vex, message);
        await data.Characters.ChangeInboxAsync(kira, "shade", isOpen: true);

        using var edited = await data.Characters.EditAsync(vex, contact, "Shadow");
        var saved = await ContactsTestData.SavedAsync(edited);
        await data.Characters.ChangeInboxAsync(kira, "ghost", isOpen: true);

        Assert.Equal("#ghost@public", (await data.ContactAsync(vex, saved.ContactId)).Address);
    }

    [Fact]
    public async Task AddingTheSenderOfAHandAddedAddressOffersTheLink()
    {
        var (_, vex, message) = await ReceivedAsync();
        var handAdded = await data.Characters.AddedAsync(vex, "#kira@public", "Kira", "Met at the bar.");

        using var response = await data.AddFromMessageAsync(vex, message);

        var error = await ReadAsync(response);
        Assert.Equal(
            (HttpStatusCode.Conflict, "errors.contactCanBeLinked", handAdded.ContactId.ToString("D"), handAdded.Version),
            (response.StatusCode, error.Property("code").GetString(),
                Assert.Single(error.Property("errors").GetProperty("contactIds").EnumerateArray()).GetString(),
                long.Parse(Assert.Single(error.Property("errors").GetProperty("versions").EnumerateArray()).GetString()!,
                    System.Globalization.CultureInfo.InvariantCulture)));
    }

    [Fact]
    public async Task LinkingAHandAddedContactKeepsItsNameAndNotesAndFollowsARename()
    {
        var (kira, vex, message) = await ReceivedAsync();
        var handAdded = await data.Characters.AddedAsync(vex, "#kira@public", "Kira", "Met at the bar.");

        using var linked = await data.LinkAsync(vex, handAdded, message);
        Assert.Equal(HttpStatusCode.OK, linked.StatusCode);
        await data.Characters.ChangeInboxAsync(kira, "shade", isOpen: true);

        Assert.Equal(new ContactSnapshot("Kira", "#shade@public", "Met at the bar."),
            Assert.Single(await data.Characters.ListAsync(vex)));
    }

    [Fact]
    public async Task LinkingAContactOfAnotherAddressIsRefused()
    {
        var (_, vex, message) = await ReceivedAsync();
        var handAdded = await data.Characters.AddedAsync(vex, "#jon@public", "Jon");

        using var response = await data.LinkAsync(vex, handAdded, message);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task AddingTheSenderTwiceIsRefused()
    {
        var (_, vex, message) = await ReceivedAsync();
        await data.AddedFromMessageAsync(vex, message);

        using var response = await data.AddFromMessageAsync(vex, message, "Again");

        Assert.Equal((HttpStatusCode.Conflict, "errors.contactAlreadyExists"),
            (response.StatusCode, (await ReadAsync(response)).Property("code").GetString()));
    }

    [Fact]
    public async Task AddingWithAnInboxChosenByTheClientIsRefusedAndAddsNothing()
    {
        var (_, vex, message) = await ReceivedAsync();

        using var response = await data.Characters.SendAsync(vex, HttpMethod.Post,
            $"{ContactsTestData.ContactsPath}/from-messages",
            new { requestId = Guid.NewGuid(), messageId = message, name = "Shadow", notes = (string?)null, linkedInboxId = Guid.NewGuid() });

        Assert.Equal((HttpStatusCode.BadRequest, 0),
            (response.StatusCode, (await data.DocumentAsync(vex, ContactsTestData.ContactsPath)).Entities().Length));
    }

    [Fact]
    public async Task HandAddedContactTakingALinkedContactsNewNameCanStillBeEdited()
    {
        var (kira, vex, message) = await ReceivedAsync();
        var linked = await data.AddedFromMessageAsync(vex, message);
        var handAdded = await data.Characters.AddedAsync(vex, "#shade@public", "Shade");
        await data.Characters.ChangeInboxAsync(kira, "shade", isOpen: true);

        using var editedLinked = await data.Characters.EditAsync(vex, linked, "Shadow", notes: "Linked.");
        using var editedHand = await data.Characters.EditAsync(vex, handAdded, "Shade too", notes: "By hand.");

        Assert.Equal((HttpStatusCode.OK, HttpStatusCode.OK), (editedLinked.StatusCode, editedHand.StatusCode));
    }

    [Fact]
    public async Task MessageToAContactAddedFromAMessageArrivesAfterARename()
    {
        var (kira, vex, message) = await ReceivedAsync();
        var contact = await data.AddedFromMessageAsync(vex, message);
        var linkVersion = (await data.ContactAsync(vex, contact.ContactId)).LinkVersion;
        await data.Characters.ChangeInboxAsync(kira, "shade", isOpen: true);

        using var sent = await data.SendToAsync(vex, Picked(contact, linkVersion));

        Assert.Equal((HttpStatusCode.Created, 1), (sent.StatusCode, await data.ReceivedCountAsync(kira)));
    }

    [Fact]
    public async Task LinkedContactAndTypedAddressOfOneInboxDeliverOnce()
    {
        var (kira, vex, message) = await ReceivedAsync();
        var contact = await data.AddedFromMessageAsync(vex, message);
        var linkVersion = (await data.ContactAsync(vex, contact.ContactId)).LinkVersion;

        using var sent = await data.SendToAsync(vex, new
        {
            contacts = new[] { new { contactId = contact.ContactId, linkVersion } },
            addresses = KiraAddress
        });

        Assert.Equal((HttpStatusCode.Created, 1), (sent.StatusCode, await data.ReceivedCountAsync(kira)));
    }

    [Fact]
    public async Task RemovedContactIsRefusedAndReachesNobody()
    {
        var (kira, vex, message) = await ReceivedAsync();
        var contact = await data.AddedFromMessageAsync(vex, message);
        var linkVersion = (await data.ContactAsync(vex, contact.ContactId)).LinkVersion;
        using var removed = await data.Characters.RemoveAsync(vex, contact);
        var jon = await data.Characters.SignedInAsync("Jon", "jon");

        using var sent = await data.SendToAsync(vex, new
        {
            contacts = new[] { new { contactId = contact.ContactId, linkVersion } },
            addresses = JonAddress
        });

        var error = await ReadAsync(sent);
        Assert.Equal(
            (HttpStatusCode.Conflict, "errors.contactNotFound", contact.ContactId.ToString("D"), 0, 0),
            (sent.StatusCode, error.Property("code").GetString(),
                Assert.Single(error.Property("errors").GetProperty("contactIds").EnumerateArray()).GetString(),
                await data.ReceivedCountAsync(jon), await data.ReceivedCountAsync(kira)));
    }

    [Fact]
    public async Task ContactLinkedToAnotherInboxSinceItWasPickedIsRefused()
    {
        var (kira, vex, message) = await ReceivedAsync();
        var jon = await data.Characters.SignedInAsync("Jon", "jon");
        var fromJon = await data.SentAsync(jon, addresses: "#vex@public");
        var handAdded = await data.Characters.AddedAsync(vex, "#kira@public", "Kira");
        using var linkedToKira = await data.LinkAsync(vex, handAdded, message);
        var picked = (await data.ContactAsync(vex, handAdded.ContactId)).LinkVersion;
        var current = await ContactsTestData.SavedAsync(linkedToKira);
        using var typed = await data.Characters.EditAsync(vex, current, "Kira", "#jon@public");
        using var linkedToJon = await data.LinkAsync(vex, await ContactsTestData.SavedAsync(typed), fromJon.MessageId);
        Assert.Equal(HttpStatusCode.OK, linkedToJon.StatusCode);

        using var sent = await data.SendToAsync(vex, Picked(handAdded, picked));

        Assert.Equal((HttpStatusCode.Conflict, "errors.contactNotFound", 0, 0),
            (sent.StatusCode, (await ReadAsync(sent)).Property("code").GetString(), await data.ReceivedCountAsync(jon), await data.ReceivedCountAsync(kira)));
    }

    [Fact]
    public async Task RepeatedSendToAContactRemovedSinceAnswersTheFirstResult()
    {
        var (kira, vex, message) = await ReceivedAsync();
        var contact = await data.AddedFromMessageAsync(vex, message);
        var linkVersion = (await data.ContactAsync(vex, contact.ContactId)).LinkVersion;
        var requestId = Guid.NewGuid();
        using var first = await data.SendToAsync(vex, Picked(contact, linkVersion), requestId);
        var firstBody = await first.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        await data.Characters.ChangeInboxAsync(kira, "shade", isOpen: true);
        using var removed = await data.Characters.RemoveAsync(vex, contact);

        using var repeat = await data.SendToAsync(vex, Picked(contact, linkVersion), requestId);

        Assert.Equal((HttpStatusCode.Created, firstBody, 1),
            (repeat.StatusCode, await repeat.Content.ReadAsStringAsync(TestContext.Current.CancellationToken),
                await data.ReceivedCountAsync(kira)));
    }

    [Fact]
    public async Task AddingTheSenderOfAMessageNotReceivedIsNotFound()
    {
        var (kira, _, message) = await ReceivedAsync();

        using var response = await data.AddFromMessageAsync(kira, message);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task AddingTheSenderOfAHiddenMessageIsNotFound()
    {
        var (_, vex, message) = await ReceivedAsync();
        using var hidden = await data.HideAsync(vex, "inbox", message);

        using var response = await data.AddFromMessageAsync(vex, message);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private async Task<(SignedInCharacter Kira, SignedInCharacter Vex, Guid MessageId)> ReceivedAsync()
    {
        var kira = await data.Characters.SignedInAsync();
        var vex = await data.Characters.SignedInAsync("Vex", "vex");
        var sent = await data.SentAsync(kira, addresses: "#vex@public");
        return (kira, vex, sent.MessageId);
    }

    private static object Picked(SavedContactSnapshot contact, long? linkVersion) =>
        new { contacts = new[] { new { contactId = contact.ContactId, linkVersion } } };
}
