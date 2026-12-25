using Marten;
using SciFiLarpNetwork.Backend.Domain.MedicalAnalyses;
using SciFiLarpNetwork.Backend.Infrastructure.Conditions.ConditionDocuments;
using SciFiLarpNetwork.Backend.Infrastructure.Players.PlayerDocuments;

namespace SciFiLarpNetwork.Backend.Infrastructure.MedicalAnalyses;

/// <summary>Finds what a sample shows now. Archived conditions still show.</summary>
internal static class SampleExamination
{
    private static readonly ExaminedSample NotRecognized = new(MedicalAnalysisFinding.NotRecognized, []);
    private static readonly ExaminedSample NotBloodSample = new(MedicalAnalysisFinding.NotBloodSample, []);

    public static Task<ExaminedSample> ExamineAsync(IQuerySession session, AnalysedSample sample,
        CancellationToken cancellationToken) =>
        sample switch
        {
            { SampleCode: { } code } => ExamineSampleCodeAsync(session, code, cancellationToken),
            { QrIdentifier: { } identifier } => ExamineBloodAsync(session, identifier, cancellationToken),
            _ => Task.FromResult(NotBloodSample)
        };

    private static async Task<ExaminedSample> ExamineSampleCodeAsync(IQuerySession session, string code,
        CancellationToken cancellationToken) =>
        await session.LoadAsync<ConditionSampleCodeDocument>(code, cancellationToken) is { } sample
        && await session.LoadAsync<ConditionDocument>(sample.ConditionId, cancellationToken) is { } condition
            ? new ExaminedSample(MedicalAnalysisFinding.Conditions, [ToAnalysed(condition)], SampleCode: code)
            : NotRecognized;

    /// <summary>The character may have any status and may be archived, so a dead character can be examined.</summary>
    private static async Task<ExaminedSample> ExamineBloodAsync(IQuerySession session, string qrIdentifier,
        CancellationToken cancellationToken)
    {
        var character = await session.Query<CharacterDocument>()
            .FirstOrDefaultAsync(character => character.QrIdentifier == qrIdentifier, cancellationToken);
        if (character is null)
        {
            return NotBloodSample;
        }

        var conditionIds = character.Conditions.Select(assignment => assignment.ConditionId).ToArray();
        if (conditionIds.Length == 0)
        {
            return new ExaminedSample(MedicalAnalysisFinding.Healthy, [], ScannedCharacterId: character.Id);
        }

        var conditions = await session.LoadManyAsync<ConditionDocument>(cancellationToken, conditionIds);
        return new ExaminedSample(
            MedicalAnalysisFinding.Conditions,
            [.. conditions.OrderBy(condition => condition.NormalizedName, StringComparer.Ordinal).Select(ToAnalysed)],
            ScannedCharacterId: character.Id);
    }

    private static AnalysedCondition ToAnalysed(ConditionDocument condition) =>
        new(condition.Id, condition.Name, condition.Description);
}
