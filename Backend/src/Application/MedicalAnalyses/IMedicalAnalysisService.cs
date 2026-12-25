namespace SciFiLarpNetwork.Backend.Application.MedicalAnalyses;

/// <summary>Fictional medical analyses, whose result comes only after a wait the server controls (WEBFORM-06, WEBFORM-07).</summary>
public interface IMedicalAnalysisService
{
    /// <summary>
    /// Starts an analysis of a typed sample code, which replaces the character's running one. The same
    /// <paramref name="requestId"/> again returns the first analysis and starts nothing.
    /// </summary>
    Task<MedicalAnalysisAnswer> StartAsync(MedicalAnalyst analyst, Guid requestId, string? sampleCode,
        CancellationToken cancellationToken = default);

    /// <summary>
    /// Starts an analysis of a scanned code, by the same rules: a character's card is a blood sample of that character,
    /// and a sample code gives what it gives when typed. Any other code is analysed too, and found to be no blood sample.
    /// </summary>
    Task<MedicalAnalysisAnswer> StartScannedAsync(MedicalAnalyst analyst, Guid requestId, string scannedCode,
        CancellationToken cancellationToken = default);

    /// <returns>The seconds left while the analysis runs, and then its result.</returns>
    Task<MedicalAnalysisAnswer> GetAsync(MedicalAnalyst analyst, Guid analysisId,
        CancellationToken cancellationToken = default);

    /// <summary>Stops the analysis if it still runs; otherwise changes nothing.</summary>
    Task StopAsync(MedicalAnalyst analyst, Guid analysisId, CancellationToken cancellationToken = default);
}
