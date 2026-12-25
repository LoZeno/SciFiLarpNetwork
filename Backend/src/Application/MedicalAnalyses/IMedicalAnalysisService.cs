namespace SciFiLarpNetwork.Backend.Application.MedicalAnalyses;

/// <summary>Fictional medical analyses, whose result comes only after a wait the server controls (WEBFORM-06).</summary>
public interface IMedicalAnalysisService
{
    /// <summary>
    /// Starts an analysis of a sample code, which replaces the character's running one. The same
    /// <paramref name="requestId"/> again returns the first analysis and starts nothing.
    /// </summary>
    Task<MedicalAnalysisAnswer> StartAsync(MedicalAnalyst analyst, Guid requestId, string? sampleCode,
        CancellationToken cancellationToken = default);

    /// <returns>The seconds left while the analysis runs, and then its result.</returns>
    Task<MedicalAnalysisAnswer> GetAsync(MedicalAnalyst analyst, Guid analysisId,
        CancellationToken cancellationToken = default);

    /// <summary>Stops the analysis if it still runs; otherwise changes nothing.</summary>
    Task StopAsync(MedicalAnalyst analyst, Guid analysisId, CancellationToken cancellationToken = default);
}
