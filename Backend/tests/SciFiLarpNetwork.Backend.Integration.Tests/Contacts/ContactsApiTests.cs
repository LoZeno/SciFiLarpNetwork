using System.Net;
using SciFiLarpNetwork.Backend.Domain.Events.ContactEvents;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using static SciFiLarpNetwork.Backend.Tests.Integration.Contacts.ContactsTestData;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Contacts;

/// <summary>A character's own contacts over HTTP (WEBFORM-34).</summary>
[Collection("Contacts database")]
public sealed class ContactsApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private readonly ContactsTestData data = new(factory);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task ContactsAreListedByName()
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira, "#zed@public", "Zed");
        await data.AddedAsync(kira, "#ada@public", "ada");
        await data.AddedAsync(kira, "#vex@public", "Vex");

        Assert.Equal(["ada", "Vex", "Zed"], (await data.ListAsync(kira)).Select(contact => contact.Name));
    }

    [Fact]
    public async Task AddedContactIsStoredTrimmedAndInLowerCase()
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira, "#VEX@Public", "  Vex ", "Owes me **200** credits\n\n- since spring");

        Assert.Equal(
            [new ContactSnapshot("Vex", "#vex@public", "Owes me 200 credits\nsince spring")],
            await data.ListAsync(kira));
    }

    [Theory]
    [InlineData("**Owes** me\nSince spring", "Owes me")]
    [InlineData("**Owes\nme**", "Owes")]
    [InlineData("1. > Ask Zed\n2. Call Vex", "Ask Zed")]
    [InlineData("```\n\nOwes me\n200\n```", "Owes me")]
    [InlineData("", "")]
    public async Task ListShowsTheFirstLineOfTheNotes(string notes, string expected)
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira, "#vex@public", "Vex", notes);

        Assert.Equal(expected, await data.OnlyFirstLineAsync(kira));
    }

    [Fact]
    public async Task ContactShowsItsNotesAsTypedAndAsBlocks()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira, notes: "Meet **Vex**");

        using var response = await data.SendAsync(kira, HttpMethod.Get, $"{ContactsPath}/{contact.ContactId:D}");
        var document = await ReadAsync(response);

        Assert.Equal(
            ("Meet **Vex**", "Vex", true),
            (document.Property("notes").GetString(),
                document.Property("notesBlocks")[0].GetProperty("inlines")[1].GetProperty("text").GetString(),
                document.Property("notesBlocks")[0].GetProperty("inlines")[1].GetProperty("isBold").GetBoolean()));
    }

    [Fact]
    public async Task TwoContactsMayHaveTheSameName()
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira, "#vex@public", "Vex");
        await data.AddedAsync(kira, "#vex2@public", "Vex");

        Assert.Equal(2, (await data.ListAsync(kira)).Length);
    }

    [Fact]
    public async Task AnotherCharactersContactsAreNotListed()
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira);
        var vex = await data.SignedInAsync("Vex", "vex");

        Assert.Empty(await data.ListAsync(vex));
    }

    [Fact]
    public async Task AnotherCharactersContactCannotBeRead()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira);
        var vex = await data.SignedInAsync("Vex", "vex");

        using var response = await data.SendAsync(vex, HttpMethod.Get, $"{ContactsPath}/{contact.ContactId:D}");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task AnotherCharactersContactCannotBeEdited()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira);
        var vex = await data.SignedInAsync("Vex", "vex");
        using var response = await data.EditAsync(vex, contact, "Taken over");

        Assert.Equal("Vex", (await data.ListAsync(kira)).Single().Name);
    }

    [Fact]
    public async Task AnotherCharactersContactCannotBeRemoved()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira);
        var vex = await data.SignedInAsync("Vex", "vex");
        using var response = await data.RemoveAsync(vex, contact);

        Assert.Single(await data.ListAsync(kira));
    }

    [Theory]
    [MemberData(nameof(EveryRequest))]
    public async Task EveryRequestIsRefusedWithoutAnInbox(string method, string path, object? payload)
    {
        var kira = await data.SignedInAsync(inbox: null);

        using var response = await data.SendAsync(kira, HttpMethod.Parse(method), ContactsPath + path, payload);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.noSenderInbox"), await ErrorAsync(response));
    }

    [Theory]
    [MemberData(nameof(EveryRequest))]
    public async Task EveryRequestIsRefusedOnceTheInboxIsClosed(string method, string path, object? payload)
    {
        var kira = await data.SignedInAsync();
        await data.ChangeInboxAsync(kira, "kira", isOpen: false);

        using var response = await data.SendAsync(kira, HttpMethod.Parse(method), ContactsPath + path, payload);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.noSenderInbox"), await ErrorAsync(response));
    }

    [Fact]
    public async Task AnInboxOpenedAgainStillHasItsContacts()
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira);
        await data.ChangeInboxAsync(kira, "kira", isOpen: false);
        await data.ChangeInboxAsync(kira, "kira", isOpen: true);

        Assert.Single(await data.ListAsync(kira));
    }

    [Fact]
    public async Task RequestWithoutASessionIsRefused()
    {
        var kira = await data.SignedInAsync();

        using var response = await data.SendAsync(kira with { Cookies = kira.Cookies.Split(';')[0] }, HttpMethod.Get, ContactsPath);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Unauthorized, "errors.characterSessionEnded"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SessionLinksContactsOnlyWithAnOpenInbox(bool isOpen)
    {
        var kira = await data.SignedInAsync();
        await data.ChangeInboxAsync(kira, "kira", isOpen);

        using var response = await data.SendAsync(kira, HttpMethod.Get, $"{DevicePath}/character-session");
        var href = (await ReadAsync(response)).LinkHref("urn:scifilarnetwork:rels:contacts");

        Assert.Equal(isOpen ? ContactsPath : null, href);
    }

    [Fact]
    public async Task ContactLooksTheSameWhateverHappensToItsAddress()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira);
        var path = $"{ContactsPath}/{contact.ContactId:D}";
        var answers = new List<string> { await BodyAsync(kira, path) };

        var vex = await data.SignedInAsync("Vex", "vex");
        answers.Add(await BodyAsync(kira, path));
        await data.ChangeInboxAsync(vex, "vex-two", isOpen: true);
        answers.Add(await BodyAsync(kira, path));
        await data.ChangeInboxAsync(vex, "vex-two", isOpen: false);
        answers.Add(await BodyAsync(kira, path));

        Assert.Single(answers.Distinct());
    }

    [Theory]
    [InlineData("#vex@public")]
    [InlineData("#nobody@public")]
    [InlineData("#nobody@nowhere")]
    public async Task AddingDoesNotTellWhetherTheAddressExists(string address)
    {
        var kira = await data.SignedInAsync();
        await data.SignedInAsync("Vex", "vex");

        using var response = await data.AddAsync(kira, address);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Theory]
    [InlineData("", "#vex@public", null, "errors.invalidName")]
    [InlineData("Vex", "", null, "errors.invalidContactAddress")]
    [InlineData("Vex", "vex@public", null, "errors.invalidContactAddress")]
    [InlineData("Vex", "#vex", null, "errors.invalidContactAddress")]
    [InlineData("Vex", "#vex@public", "a\0b", "errors.invalidNotes")]
    [InlineData("Vex", "#vex@public", "![Dock](media:7c1f0f0e-3a52-4d8c-9b1e-2f6a4f0f9a11)", "errors.playerMediaNotAllowed")]
    public async Task InvalidContactIsRefusedWithItsReason(string name, string address, string? notes, string code)
    {
        var kira = await data.SignedInAsync();

        using var response = await data.AddAsync(kira, address, name, notes);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, code), await ErrorAsync(response));
    }

    [Fact]
    public async Task AddressAlreadyInTheListIsRefused()
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira);

        using var response = await data.AddAsync(kira, "#VEX@public", "Other");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.contactAlreadyExists"), await ErrorAsync(response));
    }

    [Fact]
    public async Task AddressOfAnotherContactIsRefusedInAnEdit()
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira);
        var other = await data.AddedAsync(kira, "#zed@public", "Zed");

        using var response = await data.EditAsync(kira, other, "Zed", "#vex@public");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.contactAlreadyExists"), await ErrorAsync(response));
    }

    [Fact]
    public async Task OfTwoOverlappingAddsOfOneAddressOnlyOneIsSaved()
    {
        var kira = await data.SignedInAsync();
        factory.NextCommit.ArmBeforeSaveOf<ContactAdded>(() => data.AddedAsync(kira));

        using var response = await data.AddAsync(kira);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.contactAlreadyExists"), await ErrorAsync(response));
    }

    [Fact]
    public async Task TooDeeplyNestedNotesAreSaved()
    {
        var kira = await data.SignedInAsync();

        using var response = await data.AddAsync(kira, notes: new string('>', 200));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }

    [Fact]
    public async Task EditKeepsTheAddressThatWasNotSent()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira);
        using var response = await data.EditAsync(kira, contact, "Vexis", notes: "Moved");

        Assert.Equal([new ContactSnapshot("Vexis", "#vex@public", "Moved")], await data.ListAsync(kira));
    }

    [Fact]
    public async Task EditReturnsTheNextVersion()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira);

        using var response = await data.EditAsync(kira, contact, "Vexis");

        Assert.Equal(contact with { Version = 2 }, await SavedAsync(response));
    }

    [Fact]
    public async Task RemovalTakesOnlyThatContact()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira);
        await data.AddedAsync(kira, "#zed@public", "Zed");
        using var response = await data.RemoveAsync(kira, contact);

        Assert.Equal(["Zed"], (await data.ListAsync(kira)).Select(other => other.Name));
    }

    [Fact]
    public async Task StaleEditIsRefused()
    {
        var (kira, contact) = await EditedElsewhereAsync();

        using var response = await data.EditAsync(kira, contact, "Mine");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.changedOnAnotherDevice"), await ErrorAsync(response));
    }

    [Fact]
    public async Task StaleEditOverwritesNothing()
    {
        var (kira, contact) = await EditedElsewhereAsync();
        using var response = await data.EditAsync(kira, contact, "Mine");

        Assert.Equal("Theirs", (await data.ListAsync(kira)).Single().Name);
    }

    [Fact]
    public async Task StaleRemovalIsRefused()
    {
        var (kira, contact) = await EditedElsewhereAsync();

        using var response = await data.RemoveAsync(kira, contact);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.changedOnAnotherDevice"), await ErrorAsync(response));
    }

    [Fact]
    public async Task StaleRemovalRemovesNothing()
    {
        var (kira, contact) = await EditedElsewhereAsync();
        using var response = await data.RemoveAsync(kira, contact);

        Assert.Single(await data.ListAsync(kira));
    }

    [Fact]
    public async Task EditOfAContactRemovedElsewhereIsRefused()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira);
        using var removed = await data.RemoveAsync(kira, contact);

        using var response = await data.EditAsync(kira, contact, "Mine");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.changedOnAnotherDevice"), await ErrorAsync(response));
    }

    [Fact]
    public async Task PreviewShowsTheNotesAsBlocks()
    {
        var kira = await data.SignedInAsync();

        using var response = await PreviewAsync(kira, "## Debts");

        Assert.Equal(2, (await ReadAsync(response)).Property("blocks")[0].GetProperty("headingLevel").GetInt32());
    }

    [Fact]
    public async Task PreviewSavesNothing()
    {
        var kira = await data.SignedInAsync();
        using var response = await PreviewAsync(kira, "## Debts");

        Assert.Empty(await data.ListAsync(kira));
    }

    [Fact]
    public async Task PreviewRefusesPictures()
    {
        var kira = await data.SignedInAsync();

        using var response = await PreviewAsync(kira, "![Dock](media:7c1f0f0e-3a52-4d8c-9b1e-2f6a4f0f9a11)");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.playerMediaNotAllowed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ReadsAreNeverStoredByTheBrowser()
    {
        var kira = await data.SignedInAsync();

        using var response = await data.SendAsync(kira, HttpMethod.Get, ContactsPath);

        Assert.True(response.Headers.CacheControl!.NoStore);
    }

    /// <summary>Method, path under the contacts address, and body of every contact request.</summary>
    public static TheoryData<string, string, object?> EveryRequest()
    {
        var contact = $"/{Guid.NewGuid():D}";
        var requestId = Guid.NewGuid();
        return new TheoryData<string, string, object?>
        {
            { "GET", "", null },
            { "GET", contact, null },
            { "POST", "", new { requestId, name = "Vex", address = "#vex@public" } },
            { "PUT", contact, new { requestId, version = 1, name = "Vex" } },
            { "DELETE", contact, new { requestId, version = 1 } },
            { "POST", "/closed-requests", new { requestId, action = "add" } },
            { "POST", "/notes-preview", new { text = "Hello" } }
        };
    }

    private Task<HttpResponseMessage> PreviewAsync(SignedInCharacter character, string text) =>
        data.SendAsync(character, HttpMethod.Post, $"{ContactsPath}/notes-preview", new { text });

    private async Task<string> BodyAsync(SignedInCharacter character, string path)
    {
        using var response = await data.SendAsync(character, HttpMethod.Get, path);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
    }

    /// <returns>The contact as this device read it, before another device renamed it to "Theirs".</returns>
    private async Task<(SignedInCharacter Character, SavedContactSnapshot Contact)> EditedElsewhereAsync()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira);
        using var edited = await data.EditAsync(kira, contact, "Theirs");
        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        return (kira, contact);
    }
}
