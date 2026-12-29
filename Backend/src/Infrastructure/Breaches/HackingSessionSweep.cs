using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SciFiLarpNetwork.Backend.Infrastructure.Breaches;

/// <summary>
/// Ends the hacking sessions whose page went away, at start-up and once a minute, so the hacking log tells about their
/// breaches also when nobody uses the device again.
/// </summary>
public sealed partial class HackingSessionSweep : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly HackingSessionEnds ends;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<HackingSessionSweep> logger;

    internal HackingSessionSweep(HackingSessionEnds ends, TimeProvider timeProvider, ILogger<HackingSessionSweep> logger)
    {
        this.ends = ends;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    /// <summary>Ends every session that is over. One that cannot be ended is left for the next sweep, and the others still
    /// end.</summary>
    public async Task SweepAsync(CancellationToken cancellationToken)
    {
        foreach (var hacking in await ends.FindOverAsync(cancellationToken))
        {
            try
            {
                await ends.EndAsync(hacking, reason: null, refusal: null, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogNotEnded(exception, hacking.Id);
            }
        }
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(Interval, timeProvider);
        do
        {
            await TrySweepAsync(stoppingToken);
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    /// <summary>A failed sweep only leaves sessions for the next one, so it never stops the server.</summary>
    private async Task TrySweepAsync(CancellationToken cancellationToken)
    {
        try
        {
            await SweepAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            LogFailed(exception);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Could not end hacking session {SessionId}; the next sweep tries again.")]
    private partial void LogNotEnded(Exception exception, Guid sessionId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ending abandoned hacking sessions failed; the next sweep tries again.")]
    private partial void LogFailed(Exception exception);
}
