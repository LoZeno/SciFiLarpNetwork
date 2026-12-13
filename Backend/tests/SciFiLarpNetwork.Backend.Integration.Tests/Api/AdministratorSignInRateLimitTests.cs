using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Api;

namespace SciFiLarpNetwork.Backend.Tests.Integration.Api;

/// <summary>Sign-in attempts are limited per client address, so guesses from one device cannot go on without end.</summary>
[Collection("Api database")]
public sealed class AdministratorSignInRateLimitTests(AdministratorAuthenticationFactory factory) : IAsyncLifetime
{
    private const string SessionPath = "/local/api/v1/admin/session";
    private const string RemoteHeader = "X-Test-Remote";
    private const string WarningStart = "Too many administrator sign-in attempts";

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

        Assert.Contains($"The setting {key} must be a positive whole number; it is '{value}'.", exception?.ToString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task RateLimitSettingWithSurroundingSpacesIsUsed()
    {
        await using var configured = WithLimit("NetworkSignIn:RateLimit", permitLimit: " 3\r", windowSeconds: "+120 ");

        var limit = configured.Services.GetRequiredService<RateLimits>().For("NetworkSignIn:RateLimit");

        Assert.Equal((3, 120), (limit.PermitLimit, limit.WindowSeconds));
    }

    [Theory]
    [InlineData("AdministratorSignIn:RateLimit")]
    [InlineData("DeviceRegistration:RateLimit")]
    [InlineData("NetworkSignIn:RateLimit")]
    public async Task ConfiguredRateLimitIsUsed(string section)
    {
        await using var configured = WithLimit(section, permitLimit: "3", windowSeconds: "120");

        var limit = configured.Services.GetRequiredService<RateLimits>().For(section);

        Assert.Equal((3, 120), (limit.PermitLimit, limit.WindowSeconds));
    }

    [Fact]
    public async Task ConfiguredWindowSetsWhenToTryAgain()
    {
        await using var configured = WithLimit("AdministratorSignIn:RateLimit", permitLimit: "1", windowSeconds: "120");
        using var client = configured.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        await SignInAsync(client);

        using var response = await PostSignInAsync(client);

        Assert.True(response.Headers.RetryAfter?.Delta > TimeSpan.FromSeconds(60));
    }

    [Fact]
    public async Task LimitSetAfterASignInApplies()
    {
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions { BaseAddress = new Uri("https://localhost") });
        await SignInAsync(client);
        factory.LimitTo("AdministratorSignIn:RateLimit", 1);
        await SignInAsync(client);

        var outcome = await SignInAsync(client);

        Assert.Equal(new Outcome(HttpStatusCode.TooManyRequests, "errors.tooManySignInAttempts"), outcome);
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

    private WebApplicationFactory<Program> WithLimit(string section, string permitLimit, string windowSeconds) =>
        factory.WithWebHostBuilder(builder => builder
            .UseSetting($"{section}:PermitLimit", permitLimit)
            .UseSetting($"{section}:WindowSeconds", windowSeconds));

    private HttpClient LimitedTo(int permitLimit)
    {
        factory.LimitTo("AdministratorSignIn:RateLimit", permitLimit);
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
