using System.Net;
using System.Text.Json;
using Marten;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Devices;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Infrastructure.Devices;
using SciFiLarpNetwork.Backend.Infrastructure.Devices.DeviceDocuments;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Common.Siren;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Devices;

/// <summary>The Management application's Registered devices resource: the list, network changes and unregistering.</summary>
[Collection("Backend database integration")]
public sealed class RegisteredDevicesApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private INetworkService Networks => factory.Services.GetRequiredService<INetworkService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task VersionRootAdvertisesRegisteredDevicesToReaders()
    {
        using var client = CreateClient(factory);
        var token = await ReaderTokenAsync(factory, client);

        using var response = await SendAsync(client, HttpMethod.Get, "/local/api/v1", token);

        Assert.Equal(DevicesPath, (await ReadAsync(response)).LinkHref(SirenRelations.Devices));
    }

    [Fact]
    public async Task VersionRootDoesNotAdvertiseRegisteredDevicesToAnonymousCallers()
    {
        using var client = CreateClient(factory);

        using var response = await client.GetAsync("/local/api/v1", Token);

        Assert.Null((await ReadAsync(response)).LinkHref(SirenRelations.Devices));
    }

    [Fact]
    public async Task AnonymousCallerCannotListDevices()
    {
        using var client = CreateClient(factory);

        using var response = await client.GetAsync(DevicesPath, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ListShowsEveryDeviceInNameOrderWithItsColumns()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim", NetworkTheme.Red);
        var gate = await CreateNetworkAsync("gate", "Gate", NetworkTheme.Green);
        await RegisterAsync(client, token, "Zeta terminal", rim);
        await RegisterAsync(client, token, "Alpha terminal", rim, gate);
        await Networks.DisableNetworkAsync(gate, Token);

        using var response = await SendAsync(client, HttpMethod.Get, DevicesPath, token);

        Assert.Equal(
            [
                new DeviceRow("Alpha terminal", "local-admin", "Gate:green:False,Outer Rim:red:True"),
                new DeviceRow("Zeta terminal", "local-admin", "Outer Rim:red:True")
            ],
            Rows(await ReadAsync(response)));
    }

    [Fact]
    public async Task ADeviceStoredBeforeItsRegistrationWasListedGetsItBackOnStart()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        await RegisterAsync(client, token, "Lab terminal", await CreateNetworkAsync("rim", "Outer Rim"));
        var registered = Registration(await ListAsync(client, token));
        await DropRegistrationFromStoredDevicesAsync();

        await factory.Services.GetRequiredService<DeviceRegistrationBackfill>().StartAsync(Token);

        Assert.Equal(registered, Registration(await ListAsync(client, token)));
    }

    [Fact]
    public async Task AStoredDeviceWithoutEventsIsLeftAsItIsOnStart()
    {
        var store = factory.Services.GetRequiredService<IDocumentStore>();
        var orphan = new DeviceDocument(Guid.NewGuid(), "Orphan", "orphan", [], default, null);
        await using (var session = store.LightweightSession())
        {
            session.Store(orphan);
            await session.SaveChangesAsync(Token);
        }

        await factory.Services.GetRequiredService<DeviceRegistrationBackfill>().StartAsync(Token);

        await using var query = store.QuerySession();
        Assert.Equal("Orphan", (await query.LoadAsync<DeviceDocument>(orphan.Id, Token))?.Name);
    }

    [Fact]
    public async Task ListOffersTheEnabledNetworksDefaultFirstForTheDialogs()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        await CreateNetworkAsync("alpha", "Alpha");
        var zeta = await CreateNetworkAsync("zeta", "Zeta");
        var hidden = await CreateNetworkAsync("hidden", "Hidden");
        await Networks.MakeDefaultNetworkAsync(zeta, Token);
        await Networks.DisableNetworkAsync(hidden, Token);

        using var response = await SendAsync(client, HttpMethod.Get, DevicesPath, token);
        var document = await ReadAsync(response);

        Assert.Equal(
            "Zeta|Zeta,Alpha",
            $"{document.Property("defaultNetworkName").GetString()}|" +
            string.Join(',', document.Property("networkChoices").EnumerateArray().Select(choice => choice.GetProperty("name").GetString())));
    }

    [Fact]
    public async Task AnEmptyListHasNoDevices()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);

        using var response = await SendAsync(client, HttpMethod.Get, DevicesPath, token);

        Assert.Empty((await ReadAsync(response)).Entities());
    }

    [Fact]
    public async Task AdministratorIsOfferedEditNetworksAndUnregister()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, DevicesPath, token);

        Assert.Equal(["change-device-networks", "unregister-device"], EntityActionNames(await ReadAsync(response), 0));
    }

    [Fact]
    public async Task ReaderSeesTheListWithoutActions()
    {
        using var client = CreateClient(factory);
        var (administrator, reader) = await AdministratorAndReaderTokensAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await RegisterAsync(client, administrator, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Get, DevicesPath, reader);

        Assert.Empty(EntityActionNames(await ReadAsync(response), 0));
    }

    [Fact]
    public async Task UnregisteringRemovesTheDeviceFromTheList()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        (await SendAsync(client, HttpMethod.Delete, DeviceUrl(await DeviceIdAsync(secret)), token)).Dispose();

        using var response = await SendAsync(client, HttpMethod.Get, DevicesPath, token);

        Assert.Empty((await ReadAsync(response)).Entities());
    }

    [Fact]
    public async Task UnregisteringAnswersNoContent()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Delete, DeviceUrl(await DeviceIdAsync(secret)), token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task UnregisteringADeviceAlreadyRemovedSaysSo()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        var deviceId = await DeviceIdAsync(secret);
        (await SendAsync(client, HttpMethod.Delete, DeviceUrl(deviceId), token)).Dispose();

        using var response = await SendAsync(client, HttpMethod.Delete, DeviceUrl(deviceId), token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.deviceRegistrationRemoved"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ReaderCannotUnregister()
    {
        using var client = CreateClient(factory);
        var (administrator, reader) = await AdministratorAndReaderTokensAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, administrator, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Delete, DeviceUrl(await DeviceIdAsync(secret)), reader);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task UnregisteringIsAttributedToTheAdministrator()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        var deviceId = await DeviceIdAsync(secret);
        (await SendAsync(client, HttpMethod.Delete, DeviceUrl(deviceId), token)).Dispose();

        var events = await factory.LoadStreamEventsAsync(deviceId);

        Assert.Equal(await AdministratorIdAsync(), events[^1].UserName);
    }

    [Fact]
    public async Task ChangingNetworksShowsTheNewNetworksInTheList()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        (await SendAsync(client, HttpMethod.Put, $"{DeviceUrl(await DeviceIdAsync(secret))}/networks", token,
            payload: new { version = 1, networkIds = new[] { gate } })).Dispose();

        using var response = await SendAsync(client, HttpMethod.Get, DevicesPath, token);

        Assert.Equal("Gate:blue:True", Rows(await ReadAsync(response)).Single().Networks);
    }

    [Fact]
    public async Task ChangingNetworksFromAStaleVersionIsAConcurrentChange()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        var path = $"{DeviceUrl(await DeviceIdAsync(secret))}/networks";
        (await SendAsync(client, HttpMethod.Put, path, token, payload: new { version = 1, networkIds = new[] { gate } })).Dispose();

        using var response = await SendAsync(client, HttpMethod.Put, path, token,
            payload: new { version = 1, networkIds = new[] { rim } });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.concurrentChange"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ChangingNetworksOfARemovedDeviceSaysSo()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        var deviceId = await DeviceIdAsync(secret);
        (await SendAsync(client, HttpMethod.Delete, DeviceUrl(deviceId), token)).Dispose();

        using var response = await SendAsync(client, HttpMethod.Put, $"{DeviceUrl(deviceId)}/networks", token,
            payload: new { version = 1, networkIds = new[] { rim } });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.NotFound, "errors.deviceRegistrationRemoved"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ChangingNetworksWithoutNetworksIsRejected()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Put, $"{DeviceUrl(await DeviceIdAsync(secret))}/networks",
            token, payload: new { version = 1, networkIds = Array.Empty<Guid>() });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.noNetworkSelected"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ReaderCannotChangeNetworks()
    {
        using var client = CreateClient(factory);
        var (administrator, reader) = await AdministratorAndReaderTokensAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var secret = await RegisterAsync(client, administrator, "Lab terminal", rim);

        using var response = await SendAsync(client, HttpMethod.Put, $"{DeviceUrl(await DeviceIdAsync(secret))}/networks",
            reader, payload: new { version = 1, networkIds = new[] { rim } });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task ChangingNetworksIsAttributedToTheAdministrator()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        var secret = await RegisterAsync(client, token, "Lab terminal", rim);
        var deviceId = await DeviceIdAsync(secret);
        (await SendAsync(client, HttpMethod.Put, $"{DeviceUrl(deviceId)}/networks", token,
            payload: new { version = 1, networkIds = new[] { gate } })).Dispose();

        var events = await factory.LoadStreamEventsAsync(deviceId);

        Assert.Equal(await AdministratorIdAsync(), events[^1].UserName);
    }

    private static string DeviceUrl(Guid deviceId) => $"{DevicesPath}/{deviceId:D}";

    private static async Task<SirenDocument> ListAsync(HttpClient client, string token)
    {
        using var response = await SendAsync(client, HttpMethod.Get, DevicesPath, token);
        return await ReadAsync(response);
    }

    private static string Registration(SirenDocument document)
    {
        var properties = document.Entities().Single().GetProperty("properties");
        return $"{properties.GetProperty("registeredAtUtc")}|{properties.GetProperty("registeredBy")}";
    }

    /// <summary>Leaves the stored devices as they were before the list showed when and by whom they were registered.</summary>
    private async Task DropRegistrationFromStoredDevicesAsync()
    {
        var store = factory.Services.GetRequiredService<IDocumentStore>();
        var table = store.Options.FindOrResolveDocumentType(typeof(DeviceDocument)).TableName.QualifiedName;
        await using var session = store.LightweightSession();
        session.QueueSqlCommand(
            $"update {table} set data = data - 'registeredAtUtc' - 'RegisteredAtUtc' - 'registeredBy' - 'RegisteredBy'");
        await session.SaveChangesAsync(Token);
    }

    private static DeviceRow[] Rows(SirenDocument document) =>
    [
        .. document.Entities()
            .Select(entity => entity.GetProperty("properties"))
            .Select(properties => new DeviceRow(
                properties.GetProperty("name").GetString()!,
                properties.GetProperty("registeredBy").GetString(),
                string.Join(',', properties.GetProperty("networks").EnumerateArray().Select(NetworkText))))
    ];

    private static string NetworkText(JsonElement network) =>
        $"{network.GetProperty("name").GetString()}:{network.GetProperty("theme").GetString()}:" +
        $"{network.GetProperty("isEnabled").GetBoolean()}";

    private static string?[] EntityActionNames(SirenDocument document, int index) =>
        document.Entities()[index].TryGetProperty("actions", out var actions)
            ? [.. actions.EnumerateArray().Select(action => action.GetProperty("name").GetString())]
            : [];

    private async Task<string> AdministratorIdAsync() =>
        (await factory.LoadAccountDocumentsAsync()).Single(account => account.UserName == "local-admin").Id.ToString("D");

    private async Task<Guid> CreateNetworkAsync(string code, string name, NetworkTheme theme = NetworkTheme.Blue) =>
        (await Networks.CreateNetworkAsync(code, new NetworkDefinition(name, null, theme), Token)).Value!.NetworkId;

    private async Task<Guid> DeviceIdAsync(string secret) =>
        (await factory.Services.GetRequiredService<IDeviceAccessService>().FindDeviceAsync(secret, Token))!.DeviceId;

    private sealed record DeviceRow(string Name, string? RegisteredBy, string Networks);
}
