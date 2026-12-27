using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace SciFiLarpNetwork.Backend.Infrastructure.HackingChallenges;

/// <summary>
/// Ends the challenges whose player went away, at start-up and once a minute, so they also end after a restart.
/// </summary>
public sealed partial class HackingChallengeSweep : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(1);

    private readonly HackingChallengeEnds ends;
    private readonly TimeProvider timeProvider;
    private readonly ILogger<HackingChallengeSweep> logger;

    internal HackingChallengeSweep(HackingChallengeEnds ends, TimeProvider timeProvider, ILogger<HackingChallengeSweep> logger)
    {
        this.ends = ends;
        this.timeProvider = timeProvider;
        this.logger = logger;
    }

    /// <summary>Ends every challenge that is over. One that cannot be ended is left for the next sweep, and the others
    /// still end.</summary>
    public async Task SweepAsync(CancellationToken cancellationToken)
    {
        foreach (var characterId in await ends.RunningCharactersAsync(cancellationToken))
        {
            try
            {
                await ends.EndIfOverAsync(characterId, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                LogNotEnded(exception, characterId);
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

    /// <summary>A failed sweep only leaves challenges for the next one, so it never stops the server.</summary>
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

    [LoggerMessage(Level = LogLevel.Warning,
        Message = "Could not end the hacking challenge of character {CharacterId}; the next sweep tries again.")]
    private partial void LogNotEnded(Exception exception, Guid characterId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Ending abandoned hacking challenges failed; the next sweep tries again.")]
    private partial void LogFailed(Exception exception);
}
