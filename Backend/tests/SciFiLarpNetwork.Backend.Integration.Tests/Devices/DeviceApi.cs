using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using SciFiLarpNetwork.Backend.Tests.Integration.Api;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Devices;

/// <summary>HTTP helpers shared by the device, registered-device and registration-code API tests.</summary>
internal static class DeviceApi
{
    public const string DevicePath = "/local/api/v1/device";
    public const string RegistrationPath = "/local/api/v1/device/registration";
    public const string DevicesPath = "/local/api/v1/devices";
    public const string CodesPath = "/local/api/v1/devices/registration-codes";
    private const string CookiePrefix = "device=";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public static HttpClient CreateClient(AdministratorAuthenticationFactory factory) =>
        factory.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });

    public static async Task<string> AdministratorTokenAsync(AdministratorAuthenticationFactory factory, HttpClient client)
    {
        await factory.BootstrapAdministratorAsync();
        return await AdministratorAuthenticationFactory.SignInAsync(client, "local-admin-password-1");
    }

    public static async Task<string> ReaderTokenAsync(AdministratorAuthenticationFactory factory, HttpClient client)
    {
        await factory.CreateReaderAccountAsync(client);
        return await AdministratorAuthenticationFactory.SignInReaderAsync(client);
    }

    public static async Task<(string Administrator, string Reader)> AdministratorAndReaderTokensAsync(
        AdministratorAuthenticationFactory factory,
        HttpClient client)
    {
        var (administrator, _) = await factory.PrepareReaderWithTokenAsync(client);
        return (administrator, await AdministratorAuthenticationFactory.SignInReaderAsync(client));
    }

    /// <returns>The code text shown to the administrator.</returns>
    public static async Task<string> IssueCodeAsync(HttpClient client, string token, params Guid[] networkIds)
    {
        using var response = await SendAsync(client, HttpMethod.Post, CodesPath, token, payload: new { networkIds });
        response.EnsureSuccessStatusCode();
        return (await ReadAsync(response)).Property("code").GetString()!;
    }

    /// <returns>The device secret from the cookie.</returns>
    public static async Task<string> RegisterAsync(HttpClient client, string token, string name, params Guid[] networkIds)
    {
        var code = await IssueCodeAsync(client, token, networkIds);
        using var response = await SendAsync(client, HttpMethod.Post, RegistrationPath, null, payload: new { code, name });
        response.EnsureSuccessStatusCode();
        return SecretOf(response)!;
    }

    public static async Task<HttpResponseMessage> SendAsync(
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

    public static string? SecretOf(HttpResponseMessage response) =>
        DeviceSetCookie(response)?.Split(';')[0][CookiePrefix.Length..];

    public static string? CookieAttributes(HttpResponseMessage response) =>
        DeviceSetCookie(response) is { } cookie ? string.Join(';', cookie.Split(';').Skip(1)).Trim() : null;

    public static async Task<SirenDocument> ReadAsync(HttpResponseMessage response) =>
        new(JsonDocument.Parse(await response.Content.ReadAsStringAsync(Token)).RootElement.Clone());

    public static async Task<ErrorSnapshot> ErrorAsync(HttpResponseMessage response) =>
        new(response.StatusCode, (await ReadAsync(response)).Property("code").GetString());

    private static string? DeviceSetCookie(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Set-Cookie", out var values)
            ? values.SingleOrDefault(value => value.StartsWith(CookiePrefix, StringComparison.Ordinal))
            : null;
}

internal sealed record ErrorSnapshot(HttpStatusCode Status, string? Code);

internal sealed record SirenDocument(JsonElement Root)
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

    /// <summary>The href of the named action, which must be offered.</summary>
    public string? ActionHref(string actionName) =>
        Root.GetProperty("actions").EnumerateArray()
            .Single(action => action.GetProperty("name").GetString() == actionName)
            .GetProperty("href").GetString();

    public JsonElement[] Entities() =>
        Root.TryGetProperty("entities", out var entities) ? [.. entities.EnumerateArray()] : [];

    public IEnumerable<string?> EntityHrefs() => Entities().Select(entity => entity.GetProperty("href").GetString());

    /// <summary>The href of the named action of the entity at <paramref name="index"/>, or null when not offered.</summary>
    public string? EntityActionHref(int index, string actionName) =>
        Entities()[index].TryGetProperty("actions", out var actions)
            ? actions.EnumerateArray()
                .Where(action => action.GetProperty("name").GetString() == actionName)
                .Select(action => action.GetProperty("href").GetString())
                .SingleOrDefault()
            : null;
}
