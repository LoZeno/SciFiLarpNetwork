using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api;

/// <summary>Sign-in attempts are limited per client address, so guesses from one device cannot go on without end.</summary>
[Collection("Api database")]
public sealed class AdministratorSignInRateLimitTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string SessionPath = "/local/api/v1/admin/session";
    private const string RemoteHeader = "X-Test-Remote";
    private const string WarningStart = "Too many administrator sign-in attempts";
    private const string PermitLimitKey = "AdministratorSignIn:RateLimit:PermitLimit";

    private sealed record Outcome(HttpStatusCode Status, string Code);

    public async ValueTask InitializeAsync() => await factory.ResetAsync();

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Theory]
    [InlineData("AdministratorSignIn:RateLimit:PermitLimit", "ten")]
    [InlineData("AdministratorSignIn:RateLimit:WindowSeconds", "0")]
    [InlineData("DeviceRegistration:RateLimit:PermitLimit", "0")]
    [InlineData("DeviceRegistration:RateLimit:WindowSeconds", "60s")]
    [InlineData("NetworkSignIn:RateLimit:PermitLimit", "-1")]
    [InlineData("NetworkSignIn:RateLimit:WindowSeconds", "ten")]
    public async Task InvalidRateLimitSettingStopsTheServer(string key, string value)
    {
        await using var misconfigured = factory.WithWebHostBuilder(builder => builder.UseSetting(key, value));

        var exception = Record.Exception(() => misconfigured.CreateClient());

        Assert.Contains(key, exception?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task SignInOverTheLimitIsRefused()
    {
        using var client = LimitedTo(2);
        await SignInAsync(client);
        await SignInAsync(client);

        var outcome = await SignInAsync(client);

        Assert.Equal(new Outcome(HttpStatusCode.TooManyRequests, "errors.tooManySignInAttempts"), outcome);
    }

    [Fact]
    public async Task RefusedSignInSaysWhenToTryAgain()
    {
        using var client = LimitedTo(1);
        await SignInAsync(client);

        using var response = await PostSignInAsync(client);

        Assert.True(response.Headers.RetryAfter?.Delta > TimeSpan.Zero);
    }

    [Fact]
    public async Task AnotherAddressKeepsItsOwnLimit()
    {
        using var client = LimitedTo(1);
        await SignInAsync(client);

        var outcome = await SignInAsync(client, fromAnotherAddress: true);

        Assert.Equal(new Outcome(HttpStatusCode.Unauthorized, "errors.unauthorized"), outcome);
    }

    [Fact]
    public async Task RefusedSignInsWriteOneWarningPerWindow()
    {
        using var client = LimitedTo(1);
        await SignInAsync(client);
        await SignInAsync(client);

        await SignInAsync(client);

        Assert.Equal(
            [$"Too many administrator sign-in attempts from {factory.ClientAddress} on /local/api/v1/admin/session; refusing them for up to 60 seconds."],
            factory.LogMessages.Messages.Where(message => message.StartsWith(WarningStart, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task RefusedSignInsWarnAgainInTheNextWindow()
    {
        using var client = LimitedTo(1);
        await SignInAsync(client);
        await SignInAsync(client);
        factory.Clock.Advance(TimeSpan.FromSeconds(61));

        await SignInAsync(client);

        Assert.Equal(2, factory.LogMessages.Messages.Count(message => message.StartsWith(WarningStart, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("ten")]
    [InlineData("0")]
    public async Task InvalidChangeWhileRunningKeepsThePreviousLimit(string permitLimit)
    {
        using var client = LimitedTo(1);
        await SignInAsync(client);
        factory.Settings.Change(PermitLimitKey, permitLimit);
        await SignInAsync(client, fromAnotherAddress: true);

        var outcome = await SignInAsync(client, fromAnotherAddress: true);

        Assert.Equal(new Outcome(HttpStatusCode.TooManyRequests, "errors.tooManySignInAttempts"), outcome);
    }

    [Fact]
    public async Task InvalidChangeWhileRunningIsLoggedOnce()
    {
        using var client = LimitedTo(1);
        await SignInAsync(client);
        factory.Settings.Change(PermitLimitKey, "0");
        await SignInAsync(client, fromAnotherAddress: true);

        await SignInAsync(client, fromAnotherAddress: true);

        Assert.Equal(
            ["Ignoring the changed AdministratorSignIn:RateLimit settings, which are not valid: AdministratorSignIn:RateLimit:PermitLimit and AdministratorSignIn:RateLimit:WindowSeconds must be positive whole numbers. The previous limit stays in force."],
            factory.LogMessages.Messages.Where(message => message.StartsWith("Ignoring the changed", StringComparison.Ordinal)));
    }

    private HttpClient LimitedTo(int permitLimit)
    {
        factory.Settings.Change(PermitLimitKey,
            permitLimit.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
    }

    private static async Task<HttpResponseMessage> PostSignInAsync(HttpClient client, bool fromAnotherAddress = false)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, SessionPath)
        {
            Content = JsonContent.Create(new { userName = "nobody", password = "wrong-password-1" })
        };
        if (fromAnotherAddress)
        {
            request.Headers.Add(RemoteHeader, "1");
        }

        return await client.SendAsync(request, TestContext.Current.CancellationToken);
    }

    private static async Task<Outcome> SignInAsync(HttpClient client, bool fromAnotherAddress = false)
    {
        using var response = await PostSignInAsync(client, fromAnotherAddress);
        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return new Outcome(response.StatusCode, body.RootElement.GetProperty("properties").GetProperty("code").GetString() ?? string.Empty);
    }
}
