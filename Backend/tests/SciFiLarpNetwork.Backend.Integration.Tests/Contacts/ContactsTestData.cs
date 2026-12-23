using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Backend.Application.LarpEvents;
using SciFiLarpNetwork.Backend.Application.Players;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Devices;
using SciFiLarpNetwork.Backend.Tests.Integration.NetworkSignIn;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Contacts;

/// <summary>Characters signed in to the default network, and the contact requests they send.</summary>
internal sealed class ContactsTestData(AdministratorAuthenticationFactory factory)
{
    public const string ContactsPath = "/local/api/v1/device/contacts";

    private const string SessionCookiePrefix = "character-session=";

    private readonly NetworkSignInTestData data = new(factory);
    private HttpClient? client;
    private string administratorToken = "";
    private Guid networkId;

    /// <summary>A character signed in on its own device, with an open inbox of that name unless told otherwise.</summary>
    public async Task<SignedInCharacter> SignedInAsync(string name = "Kira", string? inbox = "kira")
    {
        if (client is null)
        {
            client = CreateClient(factory);
            administratorToken = await AdministratorTokenAsync(factory, client);
            networkId = await data.DefaultNetworkAsync();
        }

        var deviceCookie = $"device={await RegisterAsync(client, administratorToken, $"Terminal of {name}", networkId)}";

        var signedUp = await data.SignedUpAsync(name);
        using var response = await DeviceApi.SendAsync(client, HttpMethod.Post,
            $"{DevicePath}/networks/{networkId:D}/sign-in", null,
            payload: new { accessCode = signedUp.Code }, header: ("Cookie", deviceCookie));
        var sessionCookie = response.Headers.GetValues("Set-Cookie")
            .Single(value => value.StartsWith(SessionCookiePrefix, StringComparison.Ordinal))
            .Split(';')[0];
        var character = new SignedInCharacter(signedUp.Character, $"{deviceCookie}; {sessionCookie}", signedUp.Event);
        if (inbox is not null)
        {
            await ChangeInboxAsync(character, inbox, isOpen: true);
        }

        return character;
    }

    public Task<CharacterSummary> ChangeInboxAsync(SignedInCharacter character, string name, bool isOpen) =>
        data.ChangeAsync(character.Summary, definition => definition with
        {
            Inboxes = [new InboxInput(networkId, isOpen, name)]
        });

    /// <summary>Moves the clock past the end of today's game day, which ends every session opened today.</summary>
    public void EndGameDay() => data.SetLocalNow(NetworkSignInTestData.On(1, 6));

    /// <summary>Prints the character's access card again, which ends the sessions opened with the old one.</summary>
    public Task PrintCardAgainAsync(SignedInCharacter character) =>
        data.Cards.PrintCodeAsync(character.Event!, character.Summary);

    public Task<HttpResponseMessage> SendAsync(SignedInCharacter character, HttpMethod method, string path, object? payload = null) =>
        DeviceApi.SendAsync(client!, method, path, null, payload: payload, header: ("Cookie", character.Cookies));

    public Task<HttpResponseMessage> AddAsync(SignedInCharacter character, string address = "#vex@public",
        string name = "Vex", string? notes = null, Guid? requestId = null) =>
        SendAsync(character, HttpMethod.Post, ContactsPath,
            new { requestId = requestId ?? Guid.NewGuid(), name, address, notes });

    public Task<HttpResponseMessage> EditAsync(SignedInCharacter character, SavedContactSnapshot contact,
        string name = "Vex", string? address = null, string? notes = null, Guid? requestId = null) =>
        SendAsync(character, HttpMethod.Put, $"{ContactsPath}/{contact.ContactId:D}",
            new { requestId = requestId ?? Guid.NewGuid(), version = contact.Version, name, address, notes });

    public Task<HttpResponseMessage> RemoveAsync(SignedInCharacter character, SavedContactSnapshot contact, Guid? requestId = null) =>
        SendAsync(character, HttpMethod.Delete, $"{ContactsPath}/{contact.ContactId:D}",
            new { requestId = requestId ?? Guid.NewGuid(), version = contact.Version });

    public Task<HttpResponseMessage> CloseAsync(SignedInCharacter character, string action, Guid requestId) =>
        SendAsync(character, HttpMethod.Post, $"{ContactsPath}/closed-requests", new { requestId, action });

    /// <summary>Adds a contact and checks that it worked.</summary>
    public async Task<SavedContactSnapshot> AddedAsync(SignedInCharacter character, string address = "#vex@public",
        string name = "Vex", string? notes = null, Guid? requestId = null)
    {
        using var response = await AddAsync(character, address, name, notes, requestId);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await SavedAsync(response);
    }

    public static async Task<SavedContactSnapshot> SavedAsync(HttpResponseMessage response)
    {
        var document = await ReadAsync(response);
        return new SavedContactSnapshot(
            document.Property("contactId").GetGuid(), document.Property("version").GetInt64());
    }

    public async Task<ContactSnapshot[]> ListAsync(SignedInCharacter character)
    {
        using var response = await SendAsync(character, HttpMethod.Get, ContactsPath);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return
        [
            .. (await ReadAsync(response)).Entities()
                .Select(entity => entity.GetProperty("properties"))
                .Select(contact => new ContactSnapshot(Text(contact, "name"), Text(contact, "address"), Text(contact, "notesText")))
        ];
    }

    public async Task<string> OnlyFirstLineAsync(SignedInCharacter character)
    {
        using var response = await SendAsync(character, HttpMethod.Get, ContactsPath);
        return Text(Assert.Single((await ReadAsync(response)).Entities()).GetProperty("properties"), "notesFirstLine");
    }

    private static string Text(JsonElement contact, string name) => contact.GetProperty(name).GetString()!;
}

/// <param name="Event">The event the character is registered for today; its card was printed for it.</param>
internal sealed record SignedInCharacter(CharacterSummary Summary, string Cookies, LarpEventSummary? Event = null);

internal sealed record SavedContactSnapshot(Guid ContactId, long Version);

internal sealed record ContactSnapshot(string Name, string Address, string NotesText);
