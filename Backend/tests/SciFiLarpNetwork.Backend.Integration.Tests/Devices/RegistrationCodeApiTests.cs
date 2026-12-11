using System.Globalization;
using System.Net;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Application.Networks;
using SciFiLarpNetwork.Backend.Domain.Networks;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using static SciFiLarpNetwork.Backend.Tests.Integration.Devices.DeviceApi;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Devices;

/// <summary>Issuing, listing and cancelling registration codes, and registering a device with one.</summary>
[Collection("Backend database integration")]
public sealed partial class RegistrationCodeApiTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private INetworkService Networks => factory.Services.GetRequiredService<INetworkService>();

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task IssuedCodeIsTwoGroupsOfFourWithoutLookAlikes()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        var code = await IssueCodeAsync(client, token, rim);

        Assert.Matches(CodePattern(), code);
    }

    [Fact]
    public async Task IssuedCodeExpiresInTenMinutes()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        var before = factory.Clock.GetUtcNow().AddMinutes(10);

        using var response = await SendAsync(client, HttpMethod.Post, CodesPath, token, payload: new { networkIds = new[] { rim } });

        Assert.InRange((await ReadAsync(response)).Property("expiresAtUtc").GetDateTimeOffset(), before,
            factory.Clock.GetUtcNow().AddMinutes(10));
    }

    [Fact]
    public async Task ReaderCannotIssueACode()
    {
        using var client = CreateClient(factory);
        var (_, reader) = await AdministratorAndReaderTokensAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        using var response = await SendAsync(client, HttpMethod.Post, CodesPath, reader, payload: new { networkIds = new[] { rim } });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task AnonymousCallerCannotIssueACode()
    {
        using var client = CreateClient(factory);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");

        using var response = await SendAsync(client, HttpMethod.Post, CodesPath, null, payload: new { networkIds = new[] { rim } });

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task IssuingWithoutNetworksIsRejected()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);

        using var response = await SendAsync(client, HttpMethod.Post, CodesPath, token,
            payload: new { networkIds = Array.Empty<Guid>() });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.noNetworkSelected"), await ErrorAsync(response));
    }

    [Fact]
    public async Task IssuingForADisabledNetworkIsRejected()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await Networks.DisableNetworkAsync(rim, Token);

        using var response = await SendAsync(client, HttpMethod.Post, CodesPath, token, payload: new { networkIds = new[] { rim } });

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.networkUnavailable"), await ErrorAsync(response));
    }

    [Fact]
    public async Task UnusedCodesAreListedWithTheirIssuerAndNetworks()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        await IssueCodeAsync(client, token, rim, gate);

        using var response = await SendAsync(client, HttpMethod.Get, CodesPath, token);
        var properties = (await ReadAsync(response)).Entities().Single().GetProperty("properties");

        Assert.Equal(
            "local-admin|Gate,Outer Rim",
            $"{properties.GetProperty("issuedBy").GetString()}|" +
            string.Join(',', properties.GetProperty("networks").EnumerateArray().Select(network => network.GetProperty("name").GetString())));
    }

    [Fact]
    public async Task TheCodeTextIsNotListed()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = await IssueCodeAsync(client, token, rim);

        using var response = await SendAsync(client, HttpMethod.Get, CodesPath, token);

        Assert.DoesNotContain(code.Replace("-", string.Empty, StringComparison.Ordinal),
            (await response.Content.ReadAsStringAsync(Token)).Replace("-", string.Empty, StringComparison.Ordinal),
            StringComparison.Ordinal);
    }

    [Fact]
    public async Task UsedCancelledAndExpiredCodesAreNotListed()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await IssueCodeAsync(client, token, rim);
        factory.Clock.Advance(TimeSpan.FromMinutes(10));
        await RegisterAsync(client, token, "Lab terminal", rim);
        await CancelAsync(client, token, await IssueCodeIdAsync(client, token, rim));
        var unused = await IssueCodeIdAsync(client, token, rim);

        using var response = await SendAsync(client, HttpMethod.Get, CodesPath, token);

        Assert.Equal([unused], (await ReadAsync(response)).Entities()
            .Select(entity => entity.GetProperty("properties").GetProperty("codeId").GetGuid()));
    }

    [Fact]
    public async Task AdministratorIsOfferedIssueAndCancel()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await IssueCodeAsync(client, token, rim);

        using var response = await SendAsync(client, HttpMethod.Get, CodesPath, token);
        var document = await ReadAsync(response);

        Assert.Equal(
            "issue-registration-code|True",
            $"{string.Join(',', document.ActionNames())}|{document.EntityActionHref(0, "cancel-registration-code") is not null}");
    }

    [Fact]
    public async Task ReaderSeesTheCodesWithoutActions()
    {
        using var client = CreateClient(factory);
        var (administrator, reader) = await AdministratorAndReaderTokensAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        await IssueCodeAsync(client, administrator, rim);

        using var response = await SendAsync(client, HttpMethod.Get, CodesPath, reader);
        var document = await ReadAsync(response);

        Assert.Equal("|False",
            $"{string.Join(',', document.ActionNames())}|{document.EntityActionHref(0, "cancel-registration-code") is not null}");
    }

    [Fact]
    public async Task ReaderCannotCancelACode()
    {
        using var client = CreateClient(factory);
        var (administrator, reader) = await AdministratorAndReaderTokensAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var codeId = await IssueCodeIdAsync(client, administrator, rim);

        using var response = await SendAsync(client, HttpMethod.Delete, $"{CodesPath}/{codeId:D}", reader);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task CancellingAUsedCodeSaysItWasUsed()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var codeId = await IssueCodeIdAsync(client, token, rim);
        await CancelAsync(client, token, codeId);

        using var response = await SendAsync(client, HttpMethod.Delete, $"{CodesPath}/{codeId:D}", token);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.registrationCodeUsed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ACodeRegistersTheDeviceForItsNetworks()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var gate = await CreateNetworkAsync("gate", "Gate");
        await CreateNetworkAsync("core", "Core");
        var code = await IssueCodeAsync(client, token, rim, gate);

        using var response = await RegisterWithCodeAsync(client, code.ToLowerInvariant().Replace("-", " ", StringComparison.Ordinal));

        Assert.Equal("Gate,Outer Rim", string.Join(',', (await ReadAsync(response)).Entities()
            .Select(entity => entity.GetProperty("properties").GetProperty("name").GetString())));
    }

    [Fact]
    public async Task AnUnknownCodeIsRefused()
    {
        using var client = CreateClient(factory);

        using var response = await RegisterWithCodeAsync(client, "ABCD-EFGH");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.BadRequest, "errors.registrationCodeUnknown"), await ErrorAsync(response));
    }

    [Fact]
    public async Task AUsedCodeIsRefused()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = await IssueCodeAsync(client, token, rim);
        (await RegisterWithCodeAsync(client, code)).Dispose();

        using var response = await RegisterWithCodeAsync(client, code, "Second terminal");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.registrationCodeUsed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task ACancelledCodeIsRefusedLikeAUsedOne()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        using var issued = await SendAsync(client, HttpMethod.Post, CodesPath, token, payload: new { networkIds = new[] { rim } });
        var document = await ReadAsync(issued);
        await CancelAsync(client, token, document.Property("codeId").GetGuid());

        using var response = await RegisterWithCodeAsync(client, document.Property("code").GetString()!);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.registrationCodeUsed"), await ErrorAsync(response));
    }

    [Fact]
    public async Task AnExpiredCodeIsRefused()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = await IssueCodeAsync(client, token, rim);
        factory.Clock.Advance(TimeSpan.FromMinutes(10));

        using var response = await RegisterWithCodeAsync(client, code);

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.Conflict, "errors.registrationCodeExpired"), await ErrorAsync(response));
    }

    [Fact]
    public async Task TwoDevicesRacingForOneCodeLetOnlyOneRegister()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        var code = await IssueCodeAsync(client, token, rim);

        var responses = await Task.WhenAll(
            RegisterWithCodeAsync(client, code, "First terminal"),
            RegisterWithCodeAsync(client, code, "Second terminal"));
        var statuses = responses.Select(response => response.StatusCode).Order().ToArray();
        foreach (var response in responses)
        {
            response.Dispose();
        }

        Assert.Equal([HttpStatusCode.Created, HttpStatusCode.Conflict], statuses);
    }

    [Fact]
    public async Task EventsHoldNeitherTheCodeNorItsHash()
    {
        using var client = CreateClient(factory);
        var token = await AdministratorTokenAsync(factory, client);
        var rim = await CreateNetworkAsync("rim", "Outer Rim");
        using var issued = await SendAsync(client, HttpMethod.Post, CodesPath, token, payload: new { networkIds = new[] { rim } });
        var document = await ReadAsync(issued);
        var code = document.Property("code").GetString()!.Replace("-", string.Empty, StringComparison.Ordinal);
        (await RegisterWithCodeAsync(client, code)).Dispose();

        var payloads = string.Join('\n', (await factory.LoadStreamEventsAsync(document.Property("codeId").GetGuid()))
            .Select(item => System.Text.Json.JsonSerializer.Serialize(item.Data, item.EventType)));

        Assert.False(payloads.Contains(code, StringComparison.OrdinalIgnoreCase) ||
                     payloads.Contains(Sha256(code), StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task RegistrationAttemptsOverTheLimitAreRefused()
    {
        await using var limited = LimitedTo(2);
        using var client = limited.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        (await RegisterWithCodeAsync(client, "ABCD-EFGH")).Dispose();
        (await RegisterWithCodeAsync(client, "ABCD-EFGH")).Dispose();

        using var response = await RegisterWithCodeAsync(client, "ABCD-EFGH");

        Assert.Equal(new ErrorSnapshot(HttpStatusCode.TooManyRequests, "errors.tooManyRegistrationAttempts"),
            await ErrorAsync(response));
    }

    [Fact]
    public async Task RefusedRegistrationAttemptsAreLogged()
    {
        await using var limited = LimitedTo(1);
        using var client = limited.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        (await RegisterWithCodeAsync(client, "ABCD-EFGH")).Dispose();

        (await RegisterWithCodeAsync(client, "ABCD-EFGH")).Dispose();

        Assert.Contains(
            "Too many device registration attempts from 127.0.0.1 on /local/api/v1/device/registration; refusing them for up to 60 seconds.",
            factory.LogMessages.Messages);
    }

    private WebApplicationFactory<Program> LimitedTo(int permitLimit) =>
        factory.WithWebHostBuilder(builder =>
            builder.UseSetting("DeviceRegistration:RateLimit:PermitLimit", permitLimit.ToString(CultureInfo.InvariantCulture)));

    private static Task<HttpResponseMessage> RegisterWithCodeAsync(HttpClient client, string code, string name = "Lab terminal") =>
        SendAsync(client, HttpMethod.Post, RegistrationPath, null, payload: new { code, name });

    private static async Task<Guid> IssueCodeIdAsync(HttpClient client, string token, params Guid[] networkIds)
    {
        using var response = await SendAsync(client, HttpMethod.Post, CodesPath, token, payload: new { networkIds });
        response.EnsureSuccessStatusCode();
        return (await ReadAsync(response)).Property("codeId").GetGuid();
    }

    private static async Task CancelAsync(HttpClient client, string token, Guid codeId)
    {
        using var response = await SendAsync(client, HttpMethod.Delete, $"{CodesPath}/{codeId:D}", token);
        response.EnsureSuccessStatusCode();
    }

    private async Task<Guid> CreateNetworkAsync(string code, string name) =>
        (await Networks.CreateNetworkAsync(code, new NetworkDefinition(name, null, NetworkTheme.Blue), Token)).Value!.NetworkId;

    private static string Sha256(string text) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(text)));

    [GeneratedRegex("^[2-9A-HJKMNP-Z]{4}-[2-9A-HJKMNP-Z]{4}$")]
    private static partial Regex CodePattern();
}
