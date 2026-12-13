namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// The rate limits, by settings section, read once at start-up; an invalid value stops the server. Like an options
/// value, each limit is one object for the life of the server, so a test host can adjust it.
/// </summary>
public sealed class RateLimits
{
    private readonly Dictionary<string, RateLimitOptions> limits;

    private RateLimits(Dictionary<string, RateLimitOptions> limits) => this.limits = limits;

    public RateLimitOptions For(string section) => limits[section];

    internal static RateLimits Read(IConfiguration configuration, params string[] sections) =>
        new(sections.ToDictionary(section => section, section => RateLimitOptions.Read(configuration, section)));
}
