using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Devices;

[Collection("Backend database integration")]
public sealed class DeviceApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string DevicePath = "/local/api/v1/device";
    private const string RegistrationPath = "/local/api/v1/device/registration";
    private const string CookiePrefix = "device=";
    private const string CookieAttributesText = "max-age=34560000; path=/local/api; secure; samesite=strict; httponly";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private INetworkService Networks => factory.Services.GetRequiredService<INetworkService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task VersionRootAdvertisesTheDeviceToAnonymousCallers()
    {
        using var client = CreateClient();

        using var response = await client.GetAsync("/local/api/v1", Token);

        Assert.Equal(DevicePath, (await ReadAsync(response)).LinkHref(SirenRelations.Device));
    }

    [Fact]
    public async Task VersionRootAdvertisesRegistrationToAdministrators()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendAsync(client, HttpMethod.Get, "/local/api/v1", token);

        Assert.Equal(RegistrationPath, (await ReadAsync(response)).LinkHref(SirenRelations.DeviceRegistration));
    }

    [Fact]
    public async Task VersionRootDoesNotAdvertiseRegistrationToReaders()
    {
        using var client = CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await SendAsync(client, HttpMethod.Get, "/local/api/v1", token);

        Assert.Null((await ReadAsync(response)).LinkHref(SirenRelations.DeviceRegistration));
    }

    [Fact]
    public async Task AnonymousCallerCannotOpenRegistration()
    {
        using var client = CreateClient();

        using var response = await client.GetAsync(RegistrationPath, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task AnonymousCallerCannotRegister()
    {
        using var client = CreateClient();
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, null, null,
            new { name = "Lab terminal", networkIds = new[] { rim } });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ReaderCannotOpenRegistration()
    {
        using var client = CreateClient();
        var token = await ReaderTokenAsync(client);

        using var response = await SendAsync(client, HttpMethod.Get, RegistrationPath, token);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ReaderCannotRegister()
    {
        using var client = CreateClient();
        var token = await ReaderTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, token, null,
            new { name = "Lab terminal", networkIds = new[] { rim } });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ReaderCannotChangeNetworks()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        await CreateReaderAsync(client, token);
        var readerToken = await AdministratorAuthenticationFactory.SignInReaderAsync(client);

        using var response = await SendAsync(client, HttpMethod.Put, RegistrationPath, readerToken, secret,
            new { version = 1, networkIds = new[] { rim } });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task NewDeviceSeesEnabledNetworksDefaultFirstThenByName()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var zeta = await CreateNetworkAsync("zeta", "Zeta", NetworkTheme.Red);
        var core = await CreateNetworkAsync("core", "Core", NetworkTheme.Green);
        var alpha = await CreateNetworkAsync("alpha", "Alpha", NetworkTheme.Purple);
        var hidden = await CreateNetworkAsync("hidden", "Hidden");
        await Networks.MakeDefaultNetworkAsync(zeta, Token);
        await Networks.DisableNetworkAsync(hidden, Token);

        using var response = await SendAsync(client, HttpMethod.Get, RegistrationPath, token);

        Assert.Equal(
            [
                new NetworkButton(zeta, "Zeta", "red", true, true),
                new NetworkButton(alpha, "Alpha", "purple", false, false),
                new NetworkButton(core, "Core", "green", false, false)
            ],
            (await ReadAsync(response)).NetworkButtons());
    }

    [Fact]
    public async Task NewDeviceIsOfferedRegistration()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendAsync(client, HttpMethod.Get, RegistrationPath, token);

        Assert.Equal(["register-device"], (await ReadAsync(response)).ActionNames());
    }

    [Fact]
    public async Task RegistrationNamesTheDefaultNetwork()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await Networks.MakeDefaultNetworkAsync(rim, Token);

        using var response = await SendAsync(client, HttpMethod.Get, RegistrationPath, token);

        Assert.Equal("Outer Rim", (await ReadAsync(response)).Property("defaultNetworkName").GetString());
    }

    [Fact]
    public async Task RegistrationWithoutADefaultNetworkLeavesItsNameOut()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        await CreateNetworkAsync("rim", "Outer Rim");

        using var response = await SendAsync(client, HttpMethod.Get, RegistrationPath, token);

        Assert.False((await ReadAsync(response)).Root.GetProperty("properties").TryGetProperty("defaultNetworkName", out _));
    }

    [Fact]
    public async Task RegisteringSetsAProtectedLongLivedCookie()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, token, null,
            new { name = "Lab terminal", networkIds = new[] { rim } });

        Assert.Equal(new CookieSnapshot(HttpStatusCode.Created, CookieAttributesText),
            new CookieSnapshot(response.StatusCode, CookieAttributes(response)));
    }

    [Fact]
    public async Task RegistrationResponseDoesNotContainTheSecret()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, token, null,
            new { name = "Lab terminal", networkIds = new[] { rim } });

        Assert.DoesNotContain(SecretOf(response)!, await response.Content.ReadAsStringAsync(Token),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RegisteringIsAttributedToTheAdministrator()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        var events = await factory.LoadStreamEventsAsync(await DeviceIdAsync(secret));

        Assert.Equal(await AdministratorIdAsync(), events.Single().UserName);
    }

    [Fact]
    public async Task ChangingNetworksIsAttributedToTheAdministrator()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        (await SendAsync(client, HttpMethod.Put, RegistrationPath, token, secret,
            new { version = 1, networkIds = new[] { gate } })).Dispose();

        var events = await factory.LoadStreamEventsAsync(await DeviceIdAsync(secret));

        Assert.Equal(await AdministratorIdAsync(), events[^1].UserName);
    }

    [Fact]
    public async Task RegisteredDeviceReopensWithItsNetworksSelected()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        await Networks.MakeDefaultNetworkAsync(rim, Token);
        var secret = await RegisterAsync(client, token, "Lab terminal", gate);

        using var response = await SendAsync(client, HttpMethod.Get, RegistrationPath, token, secret);

        Assert.Equal(
            [new NetworkButton(rim, "Outer Rim", "blue", true, false), new NetworkButton(gate, "Gate", "blue", false, true)],
            (await ReadAsync(response)).NetworkButtons());
    }

    [Fact]
    public async Task RegisteredDeviceReopensWithItsNameAndTheChangeAction()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, RegistrationPath, token, secret);
        var document = await ReadAsync(response);

        Assert.Equal(
            new { Name = (string?)"Lab terminal", Actions = "change-device-networks" },
            new
            {
                Name = document.Property("device").GetProperty("name").GetString(),
                Actions = string.Join(',', document.ActionNames())
            });
    }

    [Fact]
    public async Task RegisteringAnAlreadyRegisteredDeviceIsRejected()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, token, secret,
            new { name = "Second terminal", networkIds = new[] { rim } });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.deviceAlreadyRegistered"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ANameAlreadyUsedIsRejected()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, token, null,
            new { name = "LAB TERMINAL", networkIds = new[] { rim } });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.deviceNameAlreadyUsed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RegisteringWithoutNetworksIsRejected()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, token, null,
            new { name = "Lab terminal", networkIds = Array.Empty<Guid>() });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.noNetworkSelected"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RegisteringWithAnInvalidNameIsRejected()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, token, null,
            new { name = new string('a', 65), networkIds = new[] { rim } });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidDeviceName"), await ErrorAsync(response));
    }

    [Fact]
    public async Task RegisteringWithADisabledNetworkIsRejected()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await Networks.DisableNetworkAsync(rim, Token);

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, token, null,
            new { name = "Lab terminal", networkIds = new[] { rim } });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.networkUnavailable"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ChangingNetworksReturnsTheNewSelection()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Put, RegistrationPath, token, secret,
            new { version = 1, networkIds = new[] { gate } });

        Assert.Equal(
            [new NetworkButton(gate, "Gate", "blue", false, true), new NetworkButton(rim, "Outer Rim", "blue", false, false)],
            (await ReadAsync(response)).NetworkButtons());
    }

    [Fact]
    public async Task ChangingNetworksFromAStaleVersionIsAConcurrentChange()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        (await SendAsync(client, HttpMethod.Put, RegistrationPath, token, secret,
            new { version = 1, networkIds = new[] { gate } })).Dispose();

        using var response = await SendAsync(client, HttpMethod.Put, RegistrationPath, token, secret,
            new { version = 1, networkIds = new[] { rim } });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.concurrentChange"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ChangingNetworksOfARemovedRegistrationIsRejected()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        await UnregisterAsync(secret);

        using var response = await SendAsync(client, HttpMethod.Put, RegistrationPath, token, secret,
            new { version = 1, networkIds = new[] { rim } });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.deviceRegistrationRemoved"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnregisteredDeviceIsRefused()
    {
        using var client = CreateClient();

        using var response = await client.GetAsync(DevicePath, Token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNotRegistered"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnregisteredDeviceIsRefusedInItalian()
    {
        using var client = CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, DevicePath);
        request.Headers.AcceptLanguage.ParseAdd("it");

        using var response = await client.SendAsync(request, Token);

        Assert.Equal("Questo dispositivo non è registrato. Un amministratore deve prima registrarlo.",
            (await ReadAsync(response)).Property("detail").GetString());
    }

    [Fact]
    public async Task RemovedRegistrationIsRefusedAndItsCookieCleared()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        await UnregisterAsync(secret);

        using var response = await SendAsync(client, HttpMethod.Get, DevicePath, null, secret);

        Assert.Equal(
            new { Status = HttpStatusCode.Forbidden, Secret = (string?)"" },
            new { Status = response.StatusCode, Secret = SecretOf(response) });
    }

    [Fact]
    public async Task RegisteredDeviceSeesItsNameAndEnabledNetworks()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        await CreateNetworkAsync("core", "Core");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim, gate);
        await Networks.DisableNetworkAsync(gate, Token);

        using var response = await SendAsync(client, HttpMethod.Get, DevicePath, null, secret);
        var document = await ReadAsync(response);

        Assert.Equal(
            new { Name = (string?)"Lab terminal", Networks = $"{DevicePath}/networks/{rim:D}" },
            new { Name = document.Property("name").GetString(), Networks = string.Join(',', document.EntityHrefs()) });
    }

    [Fact]
    public async Task EveryVisitRenewsTheCookie()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, DevicePath, null, secret);

        Assert.Equal(new CookieSnapshot(HttpStatusCode.OK, CookieAttributesText),
            new CookieSnapshot(response.StatusCode, CookieAttributes(response)));
    }

    [Fact]
    public async Task DeviceOpensAnEnabledNetworkOnItsList()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, $"{DevicePath}/networks/{rim:D}", null, secret);

        Assert.Equal(
            new { Status = HttpStatusCode.OK, Name = (string?)"Outer Rim" },
            new { Status = response.StatusCode, Name = (await ReadAsync(response)).Property("name").GetString() });
    }

    [Fact]
    public async Task DeviceCannotOpenANetworkTypedByHand()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, $"{DevicePath}/networks/{gate:D}", null, secret);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNetworkNotAllowed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task DeviceCannotOpenAnUnknownNetwork()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, $"{DevicePath}/networks/{Guid.NewGuid():D}", null, secret);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNetworkNotAllowed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task DeviceCannotOpenADisabledNetworkOnItsList()
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim, gate);
        await Networks.DisableNetworkAsync(gate, Token);

        using var response = await SendAsync(client, HttpMethod.Get, $"{DevicePath}/networks/{gate:D}", null, secret);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNetworkNotAllowed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnregisteredDeviceCannotOpenANetwork()
    {
        using var client = CreateClient();
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        using var response = await client.GetAsync($"{DevicePath}/networks/{rim:D}", Token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNotRegistered"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData("Sec-Fetch-Site", "cross-site")]
    [InlineData("Sec-Fetch-Site", "same-site")]
    [InlineData("Origin", "https://attacker.example")]
    public async Task CookieCarryingChangeFromAnotherSiteIsRefused(string header, string value)
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Put, RegistrationPath, token, secret,
            new { version = 1, networkIds = new[] { rim } }, (header, value));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.forbidden"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData("Sec-Fetch-Site", "same-origin")]
    [InlineData("Origin", "https://localhost")]
    public async Task CookieCarryingChangeFromThisSiteIsAccepted(string header, string value)
    {
        using var client = CreateClient();
        var token = await AdministratorTokenAsync(client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Put, RegistrationPath, token, secret,
            new { version = 1, networkIds = new[] { rim } }, (header, value));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    private HttpClient CreateClient() =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    private async Task<string> AdministratorTokenAsync(HttpClient client)
    {
        await factory.BootstrapAdministratorAsync();
        return await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
    }

    private async Task<string> ReaderTokenAsync(HttpClient client)
    {
        await factory.CreateReaderAccountAsync(client);
        return await AdministratorAuthenticationFactory.SignInReaderAsync(client);
    }

    private static async Task CreateReaderAsync(HttpClient client, string administratorToken)
    {
        using var response = await AdministratorAuthenticationFactory.SendAuthorizedJsonAsync(client, HttpMethod.Post,
            "/local/api/v1/admin/accounts", administratorToken,
            new { userName = "auditor", password = "reader-account-password-1", role = "reader" });
        response.EnsureSuccessStatusCode();
    }

    private async Task<string> AdministratorIdAsync() =>
        (await factory.LoadAccountDocumentsAsync()).Single().Id.ToString("D");

    private async Task<Guid> CreateNetworkAsync(string code, string name, NetworkTheme theme = NetworkTheme.Blue) =>
        (await Networks.CreateNetworkAsync(code, new NetworkDefinition(name, null, theme), Token)).Value!.NetworkId;

    private static async Task<string> RegisterAsync(HttpClient client, string token, string name, params Guid[] networkIds)
    {
        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, token, null, new { name, networkIds });
        response.EnsureSuccessStatusCode();
        return SecretOf(response)!;
    }

    private async Task<Guid> DeviceIdAsync(string secret) =>
        (await factory.Services.GetRequiredService<IDeviceAccessService>().FindDeviceAsync(secret, Token))!.DeviceId;

    private async Task UnregisterAsync(string secret) =>
        await factory.Services.GetRequiredService<IDeviceRegistrationService>()
            .UnregisterAsync(await DeviceIdAsync(secret), Token);

    private static async Task<HttpResponseMessage> SendAsync(
        HttpClient client,
        HttpMethod method,
        string path,
        string? token,
        string? secret = null,
        object? payload = null,
        (string Name, string Value)? header = null)
    {
        using var request = new HttpRequestMessage(method, path);
        request.Headers.Accept.ParseAdd(SirenMediaTypes.Json);
        if (token is not null)
        {
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        }

        if (secret is not null)
        {
            request.Headers.Add("Cookie", $"{CookiePrefix}{secret}");
        }

        if (header is { } extra)
        {
            request.Headers.Add(extra.Name, extra.Value);
        }

        if (payload is not null)
        {
            request.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
        }

        return await client.SendAsync(request, Token);
    }

    private static string? DeviceSetCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.SingleOrDefault(value => value.StartsWith(CookiePrefix, StringComparison.Ordinal))
            : null;

    private static string? SecretOf(HttpResponseMessage response) =>
        DeviceSetCookie(response)?.Split(';')[0][CookiePrefix.Length..];

    private static string? CookieAttributes(HttpResponseMessage response) =>
        DeviceSetCookie(response) is { } cookie ? string.Join(';', cookie.Split(';').Skip(1)).Trim() : null;

    private static async Task<SirenDocument> ReadAsync(HttpResponseMessage response) =>
        new(JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token)).RootElement.Clone());

    private static async Task<ErrorSnapshot> ErrorAsync(HttpResponseMessage response) =>
        new(response.StatusCode, (await ReadAsync(response)).Property("code").GetString());

    private sealed record ErrorSnapshot(HttpStatusCode Status, string? Code);

    private sealed record CookieSnapshot(HttpStatusCode Status, string? Attributes);

    private sealed record NetworkButton(Guid NetworkId, string Name, string Theme, bool IsDefault, bool IsSelected);

    private sealed record SirenDocument(JsonElement Root)
    {
        public JsonElement Property(string name) => Root.GetProperty("properties").GetProperty(name);

        public string? LinkHref(string rel) =>
            Root.GetProperty("links").EnumerateArray()
                .Where(link => link.GetProperty("rel").EnumerateArray().Any(value => value.GetString() == rel))
                .Select(link => link.GetProperty("href").GetString())
                .SingleOrDefault();

        public string?[] ActionNames() =>
            Root.TryGetProperty("actions", out var actions)
                ? actions.EnumerateArray().Select(action => action.GetProperty("name").GetString()).ToArray()
                : [];

        public IEnumerable<string?> EntityHrefs() =>
            Root.GetProperty("entities").EnumerateArray().Select(entity => entity.GetProperty("href").GetString());

        public NetworkButton[] NetworkButtons() =>
            Root.GetProperty("entities").EnumerateArray()
                .Select(entity => entity.GetProperty("properties"))
                .Select(properties => new NetworkButton(
                    properties.GetProperty("networkId").GetGuid(),
                    properties.GetProperty("name").GetString()!,
                    properties.GetProperty("theme").GetString()!,
                    properties.GetProperty("isDefault").GetBoolean(),
                    properties.GetProperty("isSelected").GetBoolean()))
                .ToArray();
    }
}
