using System.Collections.Concurrent;

namespace SciFiLarpNetwork.Backend.Api;

/// <summary>
/// Writes one warning per client address and limit window when administrator sign-ins are refused, so operators can
/// spot a device guessing passwords without a flood of log lines. It never logs the user name or password.
/// </summary>
internal sealed partial class AdministratorSignInRejectionLog(
    ILogger<AdministratorSignInRejectionLog> logger,
    TimeProvider timeProvider)
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> nextWarningAt = new();

    public void Record(string clientAddress, string path, TimeSpan window)
    {
        var now = timeProvider.GetUtcNow();
        var due = nextWarningAt.GetOrAdd(clientAddress, DateTimeOffset.MinValue);
        if (now < due || !nextWarningAt.TryUpdate(clientAddress, now + window, due))
        {
            return;
        }

        LogRefused(clientAddress, path, (int)window.TotalSeconds);
    }

    [LoggerMessage(
        Level = LogLevel.Warning,
        Message = "Too many administrator sign-in attempts from {ClientAddress} on {Path}; refusing them for up to {WindowSeconds} seconds.")]
    private partial void LogRefused(string clientAddress, string path, int windowSeconds);
}
