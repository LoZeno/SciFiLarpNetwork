using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using SciFiLarpNetwork.Backend.Api;

namespace SciFiLarpNetwork.Backend.Tests.Host;

/// <summary>How the rate limits are read from the settings; the API tests check that the server uses them.</summary>
public sealed class RateLimitSettingsTests
{
    public static TheoryData<string> Sections =>
        ["AdministratorSignIn:RateLimit", "DeviceRegistration:RateLimit", "NetworkSignIn:RateLimit", "HackingChallenge:RateLimit"];

    [Theory]
    [MemberData(nameof(Sections))]
    public void ConfiguredRateLimitIsUsed(string section) =>
        Assert.Equal((3, 120), LimitOf(section, permitLimit: "3", windowSeconds: "120"));

    [Fact]
    public void RateLimitSettingWithSurroundingSpacesIsUsed() =>
        Assert.Equal((3, 120), LimitOf("NetworkSignIn:RateLimit", permitLimit: " 3\r", windowSeconds: "+120 "));

    [Theory]
    [InlineData("AdministratorSignIn:RateLimit:PermitLimit", "ten")]
    [InlineData("AdministratorSignIn:RateLimit:WindowSeconds", "0")]
    [InlineData("DeviceRegistration:RateLimit:PermitLimit", "0")]
    [InlineData("DeviceRegistration:RateLimit:WindowSeconds", "60s")]
    [InlineData("NetworkSignIn:RateLimit:PermitLimit", "-1")]
    [InlineData("NetworkSignIn:RateLimit:WindowSeconds", "ten")]
    public void InvalidRateLimitSettingIsRefused(string key, string value)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Limits(new() { [key] = value }));

        Assert.Equal($"The setting {key} must be a positive whole number; it is '{value}'.", exception.Message);
    }

    private static (int PermitLimit, int WindowSeconds) LimitOf(string section, string permitLimit, string windowSeconds)
    {
        var limit = Limits(new()
        {
            [$"{section}:PermitLimit"] = permitLimit,
            [$"{section}:WindowSeconds"] = windowSeconds
        }).For(section);
        return (limit.PermitLimit, limit.WindowSeconds);
    }

    private static RateLimits Limits(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        using var services = new ServiceCollection().AddAdministratorSignInRateLimit(configuration).BuildServiceProvider();
        return services.GetRequiredService<RateLimits>();
    }
}
