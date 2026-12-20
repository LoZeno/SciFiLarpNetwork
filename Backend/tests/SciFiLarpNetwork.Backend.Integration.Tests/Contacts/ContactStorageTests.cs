using System.Net;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Contacts;
using SciFiLarpNetwork.Backend.Domain.Contacts;
using SciFiLarpNetwork.Backend.Domain.Events.ContactEvents;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests.ClientRequestDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Contacts.ContactDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Contacts;

/// <summary>What contacts and their request ids leave in the database, and the limit (WEBFORM-34).</summary>
[Collection("Contacts database")]
public sealed class ContactStorageTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static readonly string[] Texts = ["Vex", "vex", "secret debts"];

    private readonly ContactsTestData data = new(factory);

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private IDocumentStore Store => factory.Services.GetRequiredService<IDocumentStore>();

    private ClientRequestCleanup Cleanup => factory.Services.GetRequiredService<ClientRequestCleanup>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task SavedRequestsHoldNoneOfTheContactsText()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira, notes: "secret debts");
        using var edited = await data.EditAsync(kira, contact, "Vex two", "#vex2@public", "more secret debts");
        using var removed = await data.RemoveAsync(kira, contact with { Version = 2 });
        Assert.Equal(HttpStatusCode.OK, removed.StatusCode);

        var saved = await CurrentDataAsync<ClientRequestDocument>();

        Assert.Equal((3, false), (saved.Length, saved.Any(HoldsText)));
    }

    [Fact]
    public async Task RemovedContactLeavesNothingInCurrentData()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira, notes: "secret debts");
        using var removed = await data.RemoveAsync(kira, contact);

        var lists = await CurrentDataAsync<ContactListDocument>();

        Assert.Equal((1, false), (lists.Length, lists.Any(HoldsText)));
    }

    [Fact]
    public async Task RemovedContactStaysInTheHistory()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira);
        using var removed = await data.RemoveAsync(kira, contact);
        await using var query = Store.QuerySession();

        Assert.Equal("Vex", (await query.Events.QueryRawEventDataOnly<ContactAdded>().SingleAsync(Token)).Name);
    }

    [Theory]
    [InlineData(6, 1)]
    [InlineData(8, 0)]
    public async Task RequestIdsAreDeletedAfterSevenDays(int days, int kept)
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira);
        factory.Clock.Advance(TimeSpan.FromDays(days));
        await Cleanup.DeleteExpiredAsync(Token);

        Assert.Equal(kept, (await CurrentDataAsync<ClientRequestDocument>()).Length);
    }

    [Fact]
    public async Task AddedContactKeepsThePlainTextOfItsNotes()
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira, notes: "**Owes** me\n\nDock 4");

        Assert.Equal(new StoredNotesText("Owes me\nDock 4", "Owes me"), (await OnlyStoredContactAsync()).NotesText);
    }

    [Fact]
    public async Task EditedContactKeepsThePlainTextOfItsNewNotes()
    {
        var kira = await data.SignedInAsync();
        var contact = await data.AddedAsync(kira, notes: "**Owes** me");
        using var edited = await data.EditAsync(kira, contact, "Vex", "#vex@public", "*Paid*");

        Assert.Equal(new StoredNotesText("Paid", "Paid"), (await OnlyStoredContactAsync()).NotesText);
    }

    [Fact]
    public async Task ListShowsTheStoredTextWithoutReadingTheNotesAgain()
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira, notes: "**Owes** me");
        await ReplaceNotesTextAsync(new StoredNotesText("stored", "stored"));

        Assert.Equal("stored", await data.OnlyFirstLineAsync(kira));
    }

    [Fact]
    public async Task ListShowsTheNotesOfAContactSavedWithoutTheirPlainText()
    {
        var kira = await data.SignedInAsync();
        await data.AddedAsync(kira, notes: "**Owes** me");
        await ReplaceNotesTextAsync(null);

        Assert.Equal("Owes me", await data.OnlyFirstLineAsync(kira));
    }

    [Fact]
    public async Task OneContactOverTheLimitIsRefused()
    {
        var kira = await data.SignedInAsync();
        await FillAsync(kira);

        using var response = await data.AddAsync(kira);

        Assert.Equal("errors.tooManyContacts", (await Devices.DeviceApi.ErrorAsync(response)).Code);
    }

    [Fact]
    public async Task ContactCanStillBeEditedAtTheLimit()
    {
        var kira = await data.SignedInAsync();
        await FillAsync(kira);
        Guid contactId;
        await using (var query = Store.QuerySession())
        {
            contactId = (await query.Query<ContactListDocument>().SingleAsync(Token)).Contacts[0].ContactId;
        }

        using var response = await data.EditAsync(kira, new SavedContactSnapshot(contactId, 1), "Renamed");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private async Task<StoredContact> OnlyStoredContactAsync()
    {
        await using var query = Store.QuerySession();
        return Assert.Single((await query.Query<ContactListDocument>().SingleAsync(Token)).Contacts);
    }

    private async Task ReplaceNotesTextAsync(StoredNotesText? text)
    {
        await using var session = Store.LightweightSession();
        var list = await session.Query<ContactListDocument>().SingleAsync(Token);
        session.Store(list with { Contacts = [.. list.Contacts.Select(contact => contact with { NotesText = text })] });
        await session.SaveChangesAsync(Token);
    }

    private static bool HoldsText(string json) => Texts.Any(text => json.Contains(text, StringComparison.Ordinal));

    private async Task<string[]> CurrentDataAsync<T>()
        where T : notnull
    {
        await using var query = Store.QuerySession();
        return [.. (await query.Query<T>().ToListAsync(Token)).Select(document => JsonSerializer.Serialize(document))];
    }

    /// <summary>Gives the character the most contacts an inbox may have, in one save.</summary>
    private async Task FillAsync(SignedInCharacter character)
    {
        var first = await data.AddedAsync(character, "#first@public", "First");
        Assert.NotEqual(Guid.Empty, first.ContactId);
        await using var session = Store.LightweightSession();
        var list = await session.Query<ContactListDocument>().SingleAsync(Token);
        session.Events.Append(list.Id, Enumerable.Range(1, ContactRules.MaximumContacts - 1).Select(object (number) =>
            new ContactAdded(list.Id, list.InboxId, Guid.NewGuid(), $"Contact {number}", $"#contact{number}@public", null,
                DateTimeOffset.UnixEpoch)));
        await session.SaveChangesAsync(Token);
    }
}
