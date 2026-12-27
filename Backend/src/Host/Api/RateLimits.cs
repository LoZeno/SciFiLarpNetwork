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

    /// <param name="defaultPermitLimits">Each settings section, with the permits it gives when nothing is set.</param>
    internal static RateLimits Read(IConfiguration configuration, IReadOnlyDictionary<string, int> defaultPermitLimits) =>
        new(defaultPermitLimits.ToDictionary(
            entry => entry.Key, entry => RateLimitOptions.Read(configuration, entry.Key, entry.Value)));
}
