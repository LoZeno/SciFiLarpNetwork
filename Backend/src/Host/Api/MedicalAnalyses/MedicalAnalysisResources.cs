using SciFiLarpNetwork.Backend.Api.CharacterFeatures;
using SciFiLarpNetwork.Backend.Application.MedicalAnalyses;
using SciFiLarpNetwork.Backend.Domain.Conditions;
using SciFiLarpNetwork.Backend.Domain.Skills;
using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.MedicalAnalyses;

/// <summary>Builds the Siren representations of medical analyses (WEBFORM-06, WEBFORM-07).</summary>
internal sealed class MedicalAnalysisResources(IApplicationText text, string pathBase)
{
    private const string Route = "/api/v1/device/medical-analysis";

    public static CharacterFeature Feature { get; } =
        new(SirenRelations.MedicalAnalysis, Route, "medicalAnalysis.medicalAnalysis", [GameFlag.GivesMedicalAnalysis]);

    private string ScreenPath => $"{pathBase}{Route}";

    public string AnalysisPath(Guid analysisId) => $"{ScreenPath}/analyses/{analysisId:D}";

    public SirenEntity<MedicalAnalysisScreenProperties> Screen() =>
        new()
        {
            Class = ["medical-analysis-screen"],
            Properties = new MedicalAnalysisScreenProperties(SampleCodes.MaximumLength),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = ScreenPath },
                new SirenLink { Rel = [SirenRelations.CharacterSession], Href = $"{pathBase}/api/v1/device/character-session" }
            ],
            Actions =
            [
                new SirenAction
                {
                    Name = "start-analysis",
                    Href = $"{ScreenPath}/analyses",
                    Method = "POST",
                    Type = "application/json",
                    Title = text.GetLocalizedText("medicalAnalysis.analyse"),
                    Fields =
                    [
                        new SirenField { Name = "requestId", Type = "hidden" },
                        new SirenField
                        {
                            Name = "sampleCode",
                            Type = "text",
                            Title = text.GetLocalizedText("medicalAnalysis.sampleCode")
                        }
                    ]
                },
                new SirenAction
                {
                    Name = "start-scanned-analysis",
                    Href = $"{ScreenPath}/scanned-analyses",
                    Method = "POST",
                    Type = "application/json",
                    Title = text.GetLocalizedText("medicalAnalysis.scan"),
                    Fields =
                    [
                        new SirenField { Name = "requestId", Type = "hidden" },
                        new SirenField
                        {
                            Name = "scannedCode",
                            Type = "text",
                            Title = text.GetLocalizedText("scanner.scannerInput")
                        }
                    ]
                }
            ]
        };

    public SirenEntity<MedicalAnalysisProperties> Analysis(MedicalAnalysis analysis) =>
        new()
        {
            Class = ["medical-analysis"],
            Properties = new MedicalAnalysisProperties(
                analysis.AnalysisId,
                analysis.StartedAtUtc,
                analysis.SecondsLeft,
                analysis.Result?.Finding,
                analysis.Result?.Conditions
                    .Select(condition => new AnalysedConditionProperties(condition.Name, condition.Description))
                    .ToArray()),
            Links =
            [
                new SirenLink { Rel = ["self"], Href = AnalysisPath(analysis.AnalysisId) },
                new SirenLink { Rel = [SirenRelations.MedicalAnalysis], Href = ScreenPath }
            ],
            Actions = analysis.Result is null
                ?
                [
                    new SirenAction
                    {
                        Name = "stop-analysis",
                        Href = AnalysisPath(analysis.AnalysisId),
                        Method = "DELETE",
                        Type = "application/json",
                        Title = text.GetLocalizedText("medicalAnalysis.stop")
                    }
                ]
                : null
        };
}
