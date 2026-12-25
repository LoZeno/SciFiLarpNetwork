using JasperFx;
using JasperFx.Events;
using Marten;
using SciFiLarpNetwork.Backend.Application.GameSettings;
using SciFiLarpNetwork.Backend.Application.MedicalAnalyses;
using SciFiLarpNetwork.Backend.Domain.Conditions;
using SciFiLarpNetwork.Backend.Domain.Events.MedicalAnalysisEvents;
using SciFiLarpNetwork.Backend.Domain.GameSettings;
using SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;
using SciFiLarpNetwork.Backend.Domain.StartLimits;
using SciFiLarpNetwork.Backend.Infrastructure.ClientRequests;
using SciFiLarpNetwork.Backend.Infrastructure.MedicalAnalyses.MedicalAnalysisDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Persistence.EventStore;

namespace SciFiLarpNetwork.Backend.Infrastructure.MedicalAnalyses;

/// <summary>
/// Every start is appended to the character's one stream, so of two overlapping starts the later one runs again, sees the
/// first and replaces it.
/// </summary>
internal sealed class MedicalAnalysisService(
    AttributedSessionFactory sessions,
    ClientRequestStore requests,
    IGameSettingsService<WaitTimes> waitTimes,
    TimeProvider timeProvider) : IMedicalAnalysisService
{
    private const int Attempts = 5;

    private const string StartAction = "medical-analysis/start";

    public async Task<MedicalAnalysisAnswer> StartAsync(MedicalAnalyst analyst, Guid requestId, string? sampleCode,
        CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return Refused(MedicalAnalysisOutcome.InvalidRequestId);
        }

        if (!SampleCodes.IsValid(sampleCode))
        {
            return Refused(MedicalAnalysisOutcome.InvalidSampleCode);
        }

        var code = SampleCodes.Normalize(sampleCode!);
        return await StartAsync(analyst, requestId, new AnalysedSample(code, null), code, cancellationToken);
    }

    public async Task<MedicalAnalysisAnswer> StartScannedAsync(MedicalAnalyst analyst, Guid requestId,
        string scannedCode, CancellationToken cancellationToken = default)
    {
        if (requestId == Guid.Empty)
        {
            return Refused(MedicalAnalysisOutcome.InvalidRequestId);
        }

        var sample = AnalysedSample.FromScan(scannedCode);
        return await StartAsync(analyst, requestId, sample, sample.SampleCode ?? sample.QrIdentifier ?? scannedCode,
            cancellationToken);
    }

    public async Task<MedicalAnalysisAnswer> GetAsync(MedicalAnalyst analyst, Guid analysisId,
        CancellationToken cancellationToken = default)
    {
        await using var query = sessions.QuerySession();
        return await ReadAsync(query, analyst, analysisId, cancellationToken);
    }

    public Task StopAsync(MedicalAnalyst analyst, Guid analysisId, CancellationToken cancellationToken = default) =>
        LostRaces.RetriedAsync(async () =>
        {
            await using var session = OpenSession(analyst);
            var stream = await session.Events.FetchForWriting<MedicalAnalysisDocument>(
                MedicalAnalysisRules.StreamId(analyst.CharacterId), cancellationToken);
            var now = timeProvider.GetUtcNow();
            if (stream.Aggregate is not { } latest || !IsOpenTo(latest, analyst, analysisId) || latest.ReadyAtUtc <= now)
            {
                return false;
            }

            stream.AppendOne(new MedicalAnalysisStopped(analysisId, analyst.CharacterId, now));
            await session.SaveChangesAsync(cancellationToken);
            return true;
        });

    /// <param name="requestContent">What tells this start apart from another one with the same request id.</param>
    private async Task<MedicalAnalysisAnswer> StartAsync(MedicalAnalyst analyst, Guid requestId, AnalysedSample sample,
        string requestContent, CancellationToken cancellationToken)
    {
        var request = ClientRequest.Create(analyst.CharacterId, StartAction, requestId, requestContent);
        for (var attempt = 0; attempt < Attempts; attempt++)
        {
            if (await TryStartAsync(analyst, request, sample, cancellationToken) is { } answer)
            {
                return answer;
            }
        }

        return Refused(MedicalAnalysisOutcome.ConcurrentChange);
    }

    /// <returns><see langword="null"/> when another start was saved first and nothing was written.</returns>
    private async Task<MedicalAnalysisAnswer?> TryStartAsync(MedicalAnalyst analyst, ClientRequest request, AnalysedSample sample,
        CancellationToken cancellationToken)
    {
        await using var session = OpenSession(analyst);
        if (await FindRepeatedAsync(session, analyst, request, cancellationToken) is { } repeated)
        {
            return repeated;
        }

        var stream = await session.Events.FetchForWriting<MedicalAnalysisDocument>(
            MedicalAnalysisRules.StreamId(analyst.CharacterId), cancellationToken);
        var wait = (await waitTimes.GetAsync(cancellationToken)).Values.MedicalAnalysisSeconds;
        var examined = await SampleExamination.ExamineAsync(session, sample, cancellationToken);
        var now = timeProvider.GetUtcNow();
        if (CharacterStartLimit.WaitBeforeStart(stream.Aggregate?.RecentStarts ?? [], now) is { } retryAfter)
        {
            // The latest start may be another copy of this request, saved after its id was looked up.
            return await FindRepeatedAsync(session, analyst, request, cancellationToken)
                   ?? new MedicalAnalysisAnswer(MedicalAnalysisOutcome.TooManyStarts, null, retryAfter);
        }

        var analysisId = Guid.NewGuid();
        stream.AppendOne(new MedicalAnalysisStarted(analysisId, analyst.CharacterId, analyst.CharacterSessionId,
            examined.SampleCode, examined.Finding, examined.Conditions, wait, now)
        {
            ScannedCharacterId = examined.ScannedCharacterId
        });
        requests.SaveResult(session, request, new SavedClientRequest(analysisId, RecordVersion: 1));
        return await TrySaveAsync(session, cancellationToken)
            ? await GetAsync(analyst, analysisId, CancellationToken.None)
            : null;
    }

    /// <returns>The answer to a request id used before, or <see langword="null"/> when it is new.</returns>
    private async Task<MedicalAnalysisAnswer?> FindRepeatedAsync(IQuerySession session, MedicalAnalyst analyst,
        ClientRequest request, CancellationToken cancellationToken)
    {
        var (match, first) = await ClientRequestStore.FindAsync(session, request, cancellationToken);
        return match switch
        {
            ClientRequestMatch.New => null,
            ClientRequestMatch.Repeated when first is not null =>
                await ReadAsync(session, analyst, first.RecordId, cancellationToken),
            _ => Refused(MedicalAnalysisOutcome.RequestIdInUse)
        };
    }

    private async Task<MedicalAnalysisAnswer> ReadAsync(IQuerySession session, MedicalAnalyst analyst, Guid analysisId,
        CancellationToken cancellationToken)
    {
        var latest = await session.LoadAsync<MedicalAnalysisDocument>(
            MedicalAnalysisRules.StreamId(analyst.CharacterId), cancellationToken);
        if (latest is null || !IsOpenTo(latest, analyst, analysisId))
        {
            return Refused(MedicalAnalysisOutcome.Stopped);
        }

        var left = latest.ReadyAtUtc - timeProvider.GetUtcNow();
        var isComplete = left <= TimeSpan.Zero;
        return new MedicalAnalysisAnswer(MedicalAnalysisOutcome.Succeeded, new MedicalAnalysis(
            analysisId,
            latest.StartedAtUtc,
            isComplete ? 0 : (int)Math.Ceiling(left.TotalSeconds),
            isComplete ? new MedicalAnalysisResult(latest.Finding, latest.Conditions) : null));
    }

    private static bool IsOpenTo(MedicalAnalysisDocument latest, MedicalAnalyst analyst, Guid analysisId) =>
        latest.AnalysisId == analysisId && latest.CharacterSessionId == analyst.CharacterSessionId && !latest.IsStopped;

    private IDocumentSession OpenSession(MedicalAnalyst analyst) => sessions.OpenSession(analyst.CharacterId.ToString("D"));

    /// <returns>
    /// <see langword="false"/> when another start of the character, or another copy of this request, was saved first.
    /// </returns>
    private static async Task<bool> TrySaveAsync(IDocumentSession session, CancellationToken cancellationToken)
    {
        try
        {
            return await session.TrySaveChangesAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is ExistingStreamIdCollisionException or DocumentAlreadyExistsException)
        {
            return false;
        }
    }

    private static MedicalAnalysisAnswer Refused(MedicalAnalysisOutcome outcome) => new(outcome, null);
}
