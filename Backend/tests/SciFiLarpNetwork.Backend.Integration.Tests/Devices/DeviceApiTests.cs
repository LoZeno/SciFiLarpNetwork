using System.Net;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Backend.Tests.Integration.Networks;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Devices;

/// <summary>The device's own side: registering with a code, its cookie, and the device check.</summary>
[Collection("Backend database integration")]
public sealed class DeviceApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string CookieAttributesText = "max-age=34560000; path=/local/api; secure; samesite=strict; httponly";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private INetworkService Networks => factory.Services.GetRequiredService<INetworkService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task VersionRootAdvertisesTheDeviceToAnonymousCallers()
    {
        using var client = CreateClient(factory);

        using var response = await client.GetAsync("/local/api/v1", Token);

        Assert.Equal(DevicePath, (await ReadAsync(response)).LinkHref(SirenRelations.Device));
    }

    [Fact]
    public async Task VersionRootAdvertisesRegistrationToAnonymousCallers()
    {
        using var client = CreateClient(factory);

        using var response = await client.GetAsync("/local/api/v1", Token);

        Assert.Equal(RegistrationPath, (await ReadAsync(response)).LinkHref(SirenRelations.DeviceRegistration));
    }

    [Fact]
    public async Task NewDeviceIsOfferedRegistrationWithACodeAndAName()
    {
        using var client = CreateClient(factory);

        using var response = await client.GetAsync(RegistrationPath, Token);
        var action = (await ReadAsync(response)).Root.GetProperty("actions")[0];

        Assert.Equal(
            "register-device:code,name",
            $"{action.GetProperty("name").GetString()}:" +
            string.Join(',', action.GetProperty("fields").EnumerateArray().Select(field => field.GetProperty("name").GetString())));
    }

    [Fact]
    public async Task RegisteringSetsAProtectedLongLivedCookie()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = await IssueCodeAsync(client, token, rim);

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, null,
            payload: new { code, name = "Lab terminal" });

        Assert.Equal(new CookieSnapshot(HttpStatusCode.Created, CookieAttributesText),
            new CookieSnapshot(response.StatusCode, CookieAttributes(response)));
    }

    [Fact]
    public async Task RegistrationResponseDoesNotContainTheSecret()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = await IssueCodeAsync(client, token, rim);

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, null,
            payload: new { code, name = "Lab terminal" });

        Assert.DoesNotContain(SecretOf(response)!, await response.Content.ReadAsStringAsync(Token),
            StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task RegisteringIsAttributedToTheAdministratorWhoIssuedTheCode()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        var events = await factory.LoadStreamEventsAsync(await DeviceIdAsync(secret));

        Assert.Equal(await AdministratorIdAsync(), events.Single().UserName);
    }

    [Fact]
    public async Task RegisteredDeviceSeesItsNameAndEnabledNetworksWithoutActions()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var core = await CreateNetworkAsync("core", "Core");
        await Networks.MakeDefaultNetworkAsync(rim, Token);
        var secret = await RegisterAsync(client, token, "Lab terminal", rim, gate, core);
        await Networks.DisableNetworkAsync(core, Token);

        using var response = await SendAsync(client, HttpMethod.Get, RegistrationPath, null, secret);
        var document = await ReadAsync(response);

        Assert.Equal(
            "Lab terminal|Outer Rim,Gate|",
            $"{document.Property("device").GetProperty("name").GetString()}|" +
            string.Join(',', document.Entities().Select(entity => entity.GetProperty("properties").GetProperty("name").GetString())) +
            $"|{string.Join(',', document.ActionNames())}");
    }

    [Fact]
    public async Task RegisteringAnAlreadyRegisteredDeviceIsRejected()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        var code = await IssueCodeAsync(client, token, rim);

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, null, secret,
            new { code, name = "Second terminal" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.deviceAlreadyRegistered"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ANameAlreadyUsedIsRejected()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await RegisterAsync(client, token, "Lab terminal", rim);
        var code = await IssueCodeAsync(client, token, rim);

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, null,
            payload: new { code, name = "LAB TERMINAL" });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.deviceNameAlreadyUsed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ACodeWhoseNetworksWereAllDisabledAsksForANewCode()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = await IssueCodeAsync(client, token, rim);
        await Networks.DisableNetworkAsync(rim, Token);

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, null,
            payload: new { code, name = "Lab terminal" });

        Assert.Equal(
            new ErrorSnapshot(HttpStatusCode.Conflict, "errors.registrationCodeNetworksUnavailable"),
            await ErrorAsync(response));
    }

    [Fact]
    public async Task RegisteringWithAnInvalidNameIsRejected()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = await IssueCodeAsync(client, token, rim);

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, null,
            payload: new { code, name = new string('a', 65) });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.invalidDeviceName"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnregisteredDeviceIsRefused()
    {
        using var client = CreateClient(factory);

        using var response = await client.GetAsync(DevicePath, Token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNotRegistered"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnregisteredDeviceIsRefusedInItalian()
    {
        using var client = CreateClient(factory);
        using var request = new HttpRequestMessage(HttpMethod.Get, DevicePath);
        request.Headers.AcceptLanguage.ParseAdd("it");

        using var response = await client.SendAsync(request, Token);

        Assert.Equal("Questo dispositivo non è registrato. Un amministratore deve prima registrarlo.",
            (await ReadAsync(response)).Property("detail").GetString());
    }

    [Fact]
    public async Task RemovedRegistrationIsRefusedAndItsCookieCleared()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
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
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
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
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, DevicePath, null, secret);

        Assert.Equal(new CookieSnapshot(HttpStatusCode.OK, CookieAttributesText),
            new CookieSnapshot(response.StatusCode, CookieAttributes(response)));
    }

    [Fact]
    public async Task DeviceOpensAnEnabledNetworkOnItsList()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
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
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, $"{DevicePath}/networks/{gate:D}", null, secret);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNetworkNotAllowed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task DeviceCannotOpenAnUnknownNetwork()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, $"{DevicePath}/networks/{Guid.NewGuid():D}", null, secret);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNetworkNotAllowed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task DeviceCannotOpenADisabledNetworkOnItsList()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim, gate);
        await Networks.DisableNetworkAsync(gate, Token);

        using var response = await SendAsync(client, HttpMethod.Get, $"{DevicePath}/networks/{gate:D}", null, secret);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNetworkNotAllowed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task DeviceNetworkLinksItsUploadedBackgroundImage()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await UploadBackgroundImageAsync(rim, NetworkTestImages.Png(size: 1024));
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, DevicePath, null, secret);

        Assert.Equal(BackgroundImagePath(rim), EntityLinkHref((await ReadAsync(response)).Entities()[0], SirenRelations.BackgroundImage));
    }

    [Fact]
    public async Task OpenedNetworkLinksItsUploadedBackgroundImage()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await UploadBackgroundImageAsync(rim, NetworkTestImages.Png(size: 1024));
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, $"{DevicePath}/networks/{rim:D}", null, secret);

        Assert.Equal(BackgroundImagePath(rim), (await ReadAsync(response)).LinkHref(SirenRelations.BackgroundImage));
    }

    [Fact]
    public async Task DeviceNetworkWithoutUploadedImageLinksNoBackgroundImage()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, DevicePath, null, secret);

        Assert.Null(EntityLinkHref((await ReadAsync(response)).Entities()[0], SirenRelations.BackgroundImage));
    }

    [Fact]
    public async Task DeviceLoadsTheBackgroundImageOfANetworkOnItsList()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var content = NetworkTestImages.Png(size: 1024);
        await UploadBackgroundImageAsync(rim, content);
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, BackgroundImagePath(rim), null, secret);

        Assert.Equal(content, await response.Content.ReadAsByteArrayAsync(Token));
    }

    [Fact]
    public async Task BackgroundImageMustBeRevalidatedBeforeReuse()
    {
        var (client, secret, rim) = await RegisteredDeviceWithImageAsync();
        using var clientScope = client;

        using var response = await SendAsync(client, HttpMethod.Get, BackgroundImagePath(rim), null, secret);

        Assert.Equal(new { Private = true, NoCache = true },
            new { response.Headers.CacheControl!.Private, response.Headers.CacheControl.NoCache });
    }

    [Fact]
    public async Task UnchangedBackgroundImageIsNotSentAgain()
    {
        var (client, secret, rim) = await RegisteredDeviceWithImageAsync();
        using var clientScope = client;
        using var first = await SendAsync(client, HttpMethod.Get, BackgroundImagePath(rim), null, secret);

        using var again = await SendAsync(client, HttpMethod.Get, BackgroundImagePath(rim), null, secret,
            header: ("If-None-Match", first.Headers.ETag!.ToString()));

        Assert.Equal(HttpStatusCode.NotModified, again.StatusCode);
    }

    [Fact]
    public async Task ReplacedBackgroundImageIsSentAgain()
    {
        var (client, secret, rim) = await RegisteredDeviceWithImageAsync();
        using var clientScope = client;
        using var first = await SendAsync(client, HttpMethod.Get, BackgroundImagePath(rim), null, secret);
        var replacement = NetworkTestImages.Png(size: 2048);
        await UploadBackgroundImageAsync(rim, replacement);

        using var again = await SendAsync(client, HttpMethod.Get, BackgroundImagePath(rim), null, secret,
            header: ("If-None-Match", first.Headers.ETag!.ToString()));

        Assert.Equal(replacement, await again.Content.ReadAsByteArrayAsync(Token));
    }

    [Fact]
    public async Task MissingBackgroundImageFileIsNotCachedAsTheImage()
    {
        var (client, secret, rim) = await RegisteredDeviceWithImageAsync();
        using var clientScope = client;
        var imageId = (await Networks.GetNetworkAsync(rim, Token))!.BackgroundImage!.ImageId;
        File.Delete(Path.Combine(factory.MediaRootPath, "NetworkImages", imageId.ToString("D")));

        using var response = await SendAsync(client, HttpMethod.Get, BackgroundImagePath(rim), null, secret);

        Assert.Null(response.Headers.ETag);
    }

    [Fact]
    public async Task DeviceCannotLoadTheBackgroundImageOfANetworkNotOnItsList()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        await UploadBackgroundImageAsync(gate, NetworkTestImages.Png(size: 1024));
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, BackgroundImagePath(gate), null, secret);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNetworkNotAllowed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnregisteredDeviceCannotLoadABackgroundImage()
    {
        using var client = CreateClient(factory);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await UploadBackgroundImageAsync(rim, NetworkTestImages.Png(size: 1024));

        using var response = await client.GetAsync(BackgroundImagePath(rim), Token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.deviceNotRegistered"), await ErrorAsync(response));
    }

    [Fact]
    public async Task NetworkWithoutUploadedImageHasNoBackgroundImageToLoad()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, BackgroundImagePath(rim), null, secret);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.notFound"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnregisteredDeviceCannotOpenANetwork()
    {
        using var client = CreateClient(factory);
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
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, null, secret,
            new { code = "ABCD-EFGH", name = "Second terminal" }, (header, value));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Forbidden, "errors.forbidden"), await ErrorAsync(response));
    }

    [Theory]
    [InlineData("Sec-Fetch-Site", "same-origin")]
    [InlineData("Origin", "https://localhost")]
    public async Task CookieCarryingChangeFromThisSiteReachesTheRegistration(string header, string value)
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, null, secret,
            new { code = "ABCD-EFGH", name = "Second terminal" }, (header, value));

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.deviceAlreadyRegistered"), await ErrorAsync(response));
    }

    private async Task<string> AdministratorIdAsync() =>
        (await factory.LoadAccountDocumentsAsync()).Single().Id.ToString("D");

    private async Task<Guid> CreateNetworkAsync(string code, string name, NetworkTheme theme = NetworkTheme.Blue) =>
        (await Networks.CreateNetworkAsync(code, new NetworkDefinition(name, null, theme), Token)).Value!.NetworkId;

    private async Task UploadBackgroundImageAsync(Guid networkId, byte[] content)
    {
        var network = (await Networks.GetNetworkAsync(networkId, Token))!;
        await factory.Services.GetRequiredService<INetworkBackgroundImageService>()
            .SetBackgroundImageAsync(networkId, network.Version, content, Token);
    }

    private async Task<(HttpClient Client, string Secret, Guid NetworkId)> RegisteredDeviceWithImageAsync()
    {
        var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await UploadBackgroundImageAsync(rim, NetworkTestImages.Png(size: 1024));
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        return (client, secret, rim);
    }

    private static string BackgroundImagePath(Guid networkId) => $"{DevicePath}/networks/{networkId:D}/background-image";

    private static string? EntityLinkHref(JsonElement entity, string rel) =>
        entity.TryGetProperty("links", out var links)
            ? links.EnumerateArray()
                .Where(link => link.GetProperty("rel").EnumerateArray().Any(value => value.GetString() == rel))
                .Select(link => link.GetProperty("href").GetString())
                .SingleOrDefault()
            : null;

    private async Task<Guid> DeviceIdAsync(string secret) =>
        (await factory.Services.GetRequiredService<IDeviceAccessService>().FindDeviceAsync(secret, Token))!.DeviceId;

    private async Task UnregisterAsync(string secret) =>
        await factory.Services.GetRequiredService<IDeviceRegistrationService>()
            .UnregisterAsync(await DeviceIdAsync(secret), Token);

    private sealed record CookieSnapshot(HttpStatusCode Status, string? Attributes);
}
