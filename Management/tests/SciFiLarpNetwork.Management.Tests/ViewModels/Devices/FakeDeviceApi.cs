using System.Net;
using System.Text.Json;
using SciFiLarpNetwork.Common.Siren;
using SciFiLarpNetwork.Management.Api;

namespace SciFiLarpNetwork.Management.Tests.ViewModels.Devices;

/// <summary>
/// In-memory registered devices and registration codes, answered with the same Siren shape, links and actions as the
/// backend. Readers get no actions.
/// </summary>
internal sealed class FakeDeviceApi : IManagementApiClient
{
    public const string DevicesHref = "/api/v1/devices";
    public const string CodesHref = "/api/v1/devices/registration-codes";
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);

    public bool IsAdministrator { get; set; } = true;

    public List<FakeNetwork> Networks { get; } = [];

    public List<FakeDevice> Devices { get; } = [];

    public List<FakeCode> Codes { get; } = [];

    /// <summary>Every change sent, as its action name and JSON body.</summary>
    public List<(string Action, string? Body)> Requests { get; } = [];

    /// <summary>One-shot failures for the next request of the named action.</summary>
    public Dictionary<string, Exception> Failures { get; } = [];

    /// <summary>Runs before a failing request is answered, for example to change the data behind the screen.</summary>
    public Action? OnFailure { get; set; }

    public string IssuedCode { get; set; } = "ABCD-EFGH";

    /// <summary>When set, every read of the lists fails with it, as when the connection drops.</summary>
    public Exception? ReadFailure { get; set; }

    public static FakeDeviceApi WithNetworks()
    {
        var api = new FakeDeviceApi();
        api.Networks.Add(new FakeNetwork(Guid.NewGuid(), "Public Net", "blue") { IsDefault = true });
        api.Networks.Add(new FakeNetwork(Guid.NewGuid(), "Alpha Group", "red"));
        return api;
    }

    public FakeDevice AddDevice(string name, params FakeNetwork[] networks)
    {
        var device = new FakeDevice(Guid.NewGuid(), name) { NetworkIds = [.. networks.Select(network => network.Id)] };
        Devices.Add(device);
        return device;
    }

    public FakeCode AddCode(params FakeNetwork[] networks)
    {
        var code = new FakeCode(Guid.NewGuid(), [.. networks.Select(network => network.Id)]);
        Codes.Add(code);
        return code;
    }

    public Task<SirenEntity> GetResourceAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        ReadFailure is not null ? Task.FromException<SirenEntity>(ReadFailure) : href switch
        {
            DevicesHref => Task.FromResult(DeviceCollection()),
            CodesHref => Task.FromResult(CodeCollection()),
            _ => Task.FromException<SirenEntity>(new ManagementApiException("errors.notFound", HttpStatusCode.NotFound))
        };

    public Task<SirenEntity> SubmitActionAsync(
        string apiBaseUrl,
        SirenAction action,
        JsonElement? body,
        string locale,
        CancellationToken cancellationToken = default)
    {
        if (Fail(action, body) is { } failure)
        {
            return Task.FromException<SirenEntity>(failure);
        }

        var networkIds = body!.Value.GetProperty("networkIds").Deserialize<Guid[]>()!;
        var code = AddCode([.. Networks.Where(network => networkIds.Contains(network.Id))]);
        return Task.FromResult(new SirenEntity
        {
            Class = ["registration-code"],
            Properties = Json(new
            {
                codeId = code.Id,
                code = IssuedCode,
                expiresAtUtc = code.ExpiresAtUtc,
                networks = Listed(code.NetworkIds)
            })
        });
    }

    public Task ExecuteActionAsync(string apiBaseUrl, SirenAction action, string locale, CancellationToken cancellationToken = default)
    {
        if (Fail(action, null) is { } failure)
        {
            return Task.FromException(failure);
        }

        var id = Guid.Parse(action.Href!.Split('/')[^1]);
        if (action.Name == "unregister-device")
        {
            Devices.RemoveAll(device => device.Id == id);
        }
        else
        {
            Codes.RemoveAll(code => code.Id == id);
        }

        return Task.CompletedTask;
    }

    public Task ExecuteActionAsync(
        string apiBaseUrl,
        SirenAction action,
        JsonElement body,
        string locale,
        CancellationToken cancellationToken = default)
    {
        if (Fail(action, body) is { } failure)
        {
            return Task.FromException(failure);
        }

        var device = Devices.Single(item => item.Id == Guid.Parse(action.Href!.Split('/')[^2]));
        device.NetworkIds = body.GetProperty("networkIds").Deserialize<Guid[]>()!;
        device.Version++;
        return Task.CompletedTask;
    }

    public Task<byte[]> GetImageAsync(string apiBaseUrl, string href, string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no images."));

    public Task<byte[]> GetFileAsync(string apiBaseUrl, string href, string mediaType, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake serves no files."));

    public Task<byte[]> DownloadActionAsync(string apiBaseUrl, SirenAction action, JsonElement body, string mediaType,
        string locale, CancellationToken cancellationToken = default) =>
        Task.FromException<byte[]>(new NotSupportedException("This fake prints no files."));

    public Task<ManagementSession> SignInAsync(string apiBaseUrl, string userName, string password, string locale,
        CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession(userName, "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task SignOutAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) => Task.CompletedTask;

    public Task<ManagementSession> RenewSessionAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ManagementSession("operator", "administrator", DateTimeOffset.UtcNow.AddHours(1)));

    public Task<ApiDiscovery> DiscoverAsync(string apiBaseUrl, string locale, CancellationToken cancellationToken = default) =>
        Task.FromResult(new ApiDiscovery(
            new SirenEntity { Class = ["api"], Properties = Json(new { title = "Administration" }) },
            [
                new SirenLink
                {
                    Rel = [SirenRelations.Navigation, SirenRelations.Devices],
                    Href = DevicesHref,
                    Title = "Registered devices"
                }
            ]));

    private Exception? Fail(SirenAction action, JsonElement? body)
    {
        Requests.Add((action.Name!, body?.GetRawText()));
        if (!Failures.Remove(action.Name!, out var failure))
        {
            return null;
        }

        OnFailure?.Invoke();
        return failure;
    }

    private SirenEntity DeviceCollection()
    {
        var enabled = Networks.Where(network => network.IsEnabled).OrderByDescending(network => network.IsDefault).ToArray();
        return new SirenEntity
        {
            Class = ["device-collection"],
            Properties = Json(new
            {
                title = "Registered devices",
                defaultNetworkName = enabled.FirstOrDefault(network => network.IsDefault)?.Name,
                networkChoices = enabled.Select(network => new
                {
                    networkId = network.Id,
                    code = network.Name.ToLowerInvariant(),
                    name = network.Name,
                    theme = network.Theme,
                    isDefault = network.IsDefault
                })
            }),
            Entities = [.. Devices.OrderBy(device => device.Name, StringComparer.CurrentCulture).Select(DeviceEntity)],
            Links =
            [
                new SirenLink { Rel = ["self"], Href = DevicesHref },
                new SirenLink { Rel = [SirenRelations.RegistrationCodes], Href = CodesHref }
            ]
        };
    }

    private SirenEntity CodeCollection() =>
        new()
        {
            Class = ["registration-code-collection"],
            Properties = Json(new { title = "Registration codes" }),
            Entities = [.. Codes.Select(CodeEntity)],
            Links = [new SirenLink { Rel = ["self"], Href = CodesHref }],
            Actions = IsAdministrator ? [Action("issue-registration-code", CodesHref, "POST")] : null
        };

    private SirenSubEntity DeviceEntity(FakeDevice device)
    {
        var path = $"{DevicesHref}/{device.Id:D}";
        return new SirenSubEntity
        {
            Rel = ["item"],
            Class = ["device"],
            Properties = Json(new
            {
                deviceId = device.Id,
                name = device.Name,
                registeredAtUtc = device.RegisteredAtUtc,
                registeredBy = "operator",
                version = device.Version,
                networks = Listed(device.NetworkIds)
            }),
            Actions = IsAdministrator
                ? [Action("change-device-networks", $"{path}/networks", "PUT"), Action("unregister-device", path, "DELETE")]
                : null
        };
    }

    private SirenSubEntity CodeEntity(FakeCode code) =>
        new()
        {
            Rel = ["item"],
            Class = ["registration-code"],
            Properties = Json(new
            {
                codeId = code.Id,
                issuedBy = "operator",
                issuedAtUtc = code.ExpiresAtUtc.AddMinutes(-10),
                expiresAtUtc = code.ExpiresAtUtc,
                networks = Listed(code.NetworkIds)
            }),
            Actions = IsAdministrator ? [Action("cancel-registration-code", $"{CodesHref}/{code.Id:D}", "DELETE")] : null
        };

    private object[] Listed(IEnumerable<Guid> networkIds) =>
    [
        .. Networks.Where(network => networkIds.Contains(network.Id))
            .OrderByDescending(network => network.IsDefault)
            .Select(network => new { networkId = network.Id, name = network.Name, theme = network.Theme, isEnabled = network.IsEnabled })
    ];

    private static SirenAction Action(string name, string href, string method) =>
        new() { Name = name, Href = href, Method = method, Type = "application/json" };

    private static JsonElement Json(object value) => JsonSerializer.SerializeToElement(value, JsonOptions);
}

internal sealed class FakeNetwork(Guid id, string name, string theme)
{
    public Guid Id { get; } = id;

    public string Name { get; } = name;

    public string Theme { get; } = theme;

    public bool IsDefault { get; set; }

    public bool IsEnabled { get; set; } = true;
}

internal sealed class FakeDevice(Guid id, string name)
{
    public Guid Id { get; } = id;

    public string Name { get; } = name;

    public DateTimeOffset RegisteredAtUtc { get; } = new(2026, 12, 9, 18, 30, 0, TimeSpan.Zero);

    public IReadOnlyList<Guid> NetworkIds { get; set; } = [];

    public long Version { get; set; } = 1;
}

internal sealed class FakeCode(Guid id, IReadOnlyList<Guid> networkIds)
{
    public Guid Id { get; } = id;

    public IReadOnlyList<Guid> NetworkIds { get; } = networkIds;

    public DateTimeOffset ExpiresAtUtc { get; } = new(2026, 12, 10, 9, 10, 0, TimeSpan.Zero);
}
