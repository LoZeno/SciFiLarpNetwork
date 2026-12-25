using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Mvc;
using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Api.Devices;
using SciFiLarpNetwork.Backend.Api.NetworkSignIn;
using SciFiLarpNetwork.Backend.Application.MedicalAnalyses;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;
using SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.MedicalAnalyses;

/// <summary>
/// Fictional medical analyses for characters with Gives Medical Analysis (WEBFORM-06, WEBFORM-07). The character and the session come
/// from the character session only, and the result is sent only after the wait.
/// </summary>
[ApiController]
[Route("api/v1/device/medical-analysis")]
[Produces(SirenMediaTypes.Json)]
[AllowAnonymous]
[RequireCharacterSession]
[RequireGameFlag(GameFlag.GivesMedicalAnalysis)]
public sealed class MedicalAnalysisController(IMedicalAnalysisService analyses, IApplicationText text) : ControllerBase
{
    private MedicalAnalysisResources Resources => new(text, Request.PathBase);

    private CharacterSession Character => HttpContext.Features.GetRequiredFeature<CurrentCharacterSession>().Session;

    private MedicalAnalyst Analyst => new(Character.SessionId, Character.CharacterId);

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public ActionResult<SirenEntity<MedicalAnalysisScreenProperties>> GetScreen() => Ok(Resources.Screen());

    [HttpPost("analyses")]
    public async Task<ActionResult<SirenEntity<MedicalAnalysisProperties>>> Start(
        [FromBody] MedicalAnalysisStartRequest request,
        CancellationToken cancellationToken)
    {
        var answer = await analyses.StartAsync(Analyst, request.RequestId, request.SampleCode, cancellationToken);
        return await StartedAsync(answer, cancellationToken);
    }

    /// <summary>Analyses a scanned card or sample. A code that is no sample is analysed too, and found out after the wait.</summary>
    [HttpPost("scanned-analyses")]
    public async Task<ActionResult<SirenEntity<MedicalAnalysisProperties>>> StartScanned(
        [FromBody] ScannedAnalysisStartRequest request,
        CancellationToken cancellationToken)
    {
        var answer = await analyses.StartScannedAsync(Analyst, request.RequestId, request.ScannedCode, cancellationToken);
        return await StartedAsync(answer, cancellationToken);
    }

    private async Task<ActionResult<SirenEntity<MedicalAnalysisProperties>>> StartedAsync(MedicalAnalysisAnswer answer,
        CancellationToken cancellationToken)
    {
        if (answer.RetryAfter is { } retryAfter)
        {
            await RecordGuessingAsync(retryAfter, cancellationToken);
        }

        return answer.Analysis is { } analysis
            ? Created(Resources.AnalysisPath(analysis.AnalysisId), Resources.Analysis(analysis))
            : Refused(answer.Outcome);
    }

    [HttpGet("analyses/{analysisId:guid}")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<ActionResult<SirenEntity<MedicalAnalysisProperties>>> GetAnalysis(
        Guid analysisId,
        CancellationToken cancellationToken)
    {
        var answer = await analyses.GetAsync(Analyst, analysisId, cancellationToken);
        return answer.Analysis is { } analysis ? Ok(Resources.Analysis(analysis)) : Refused(answer.Outcome);
    }

    /// <summary>The player left the screen. It succeeds when nothing runs, so sending it again is safe.</summary>
    [HttpDelete("analyses/{analysisId:guid}")]
    public async Task<IActionResult> Stop(Guid analysisId, CancellationToken cancellationToken)
    {
        await analyses.StopAsync(Analyst, analysisId, cancellationToken);
        return NoContent();
    }

    /// <summary>Names the character in the warning, so game masters can tell who is guessing codes.</summary>
    private ValueTask RecordGuessingAsync(TimeSpan retryAfter, CancellationToken cancellationToken)
    {
        var character = Character;
        var source =
            $"character \"{character.Name}\" ({character.CharacterId}) at {RateLimitRejections.ClientAddress(HttpContext)}";
        return RateLimitRejections.RecordAsync(HttpContext, MedicalAnalysisRules.StartWindow, retryAfter,
            "medical analysis", character.CharacterId.ToString("D"), _ => Task.FromResult(source), cancellationToken);
    }

    private ObjectResult Refused(MedicalAnalysisOutcome outcome) =>
        DeviceErrorResults.Create(HttpContext, MedicalAnalysisErrors.ToApiException(outcome));
}
