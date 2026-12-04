using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.ContentBodies;

/// <summary>A feature's own outcome for each shared <see cref="ContentBodyProblem"/>.</summary>
internal sealed record ContentBodyOutcomes<TOutcome>(
    TOutcome ExternalImage,
    TOutcome MissingMediaText,
    TOutcome InvalidMediaReference,
    TOutcome TooManyMedia,
    TOutcome UnknownMedia,
    TOutcome OptionsOnPicture)
    where TOutcome : struct, Enum
{
    public TOutcome? Map(ContentBodyProblem? problem) =>
        problem switch
        {
            null => null,
            ContentBodyProblem.ExternalImage => ExternalImage,
            ContentBodyProblem.MissingMediaText => MissingMediaText,
            ContentBodyProblem.InvalidMediaReference => InvalidMediaReference,
            ContentBodyProblem.TooManyMedia => TooManyMedia,
            ContentBodyProblem.UnknownMedia => UnknownMedia,
            ContentBodyProblem.OptionsOnPicture => OptionsOnPicture,
            _ => throw new ArgumentOutOfRangeException(nameof(problem), problem, "Not a content body problem.")
        };
}
