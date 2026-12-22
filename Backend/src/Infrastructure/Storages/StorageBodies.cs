using SciFiLarpNetwork.Backend.Application.Storages;
using SciFiLarpNetwork.Backend.Domain.Storages;
using SciFiLarpNetwork.Backend.Infrastructure.ContentBodies;
using SciFiLarpNetwork.Common.ContentMarkdown;

namespace SciFiLarpNetwork.Backend.Infrastructure.Storages;

/// <summary>
/// Checks Storage file bodies. Players upload no media: a body they write may keep the pictures and videos its file
/// already has, placed by game masters in the source of a copy, and nothing else.
/// </summary>
internal static class StorageBodies
{
    /// <summary>
    /// A missing picture text or a broken video option keeps its own answer, as do the media library problems. An outside
    /// picture and too many media cannot come from a player, who only keeps media, so they are an invalid body.
    /// </summary>
    public static readonly ContentBodyOutcomes<StorageOutcome> PlacementOutcomes = new(
        ExternalImage: StorageOutcome.InvalidBody,
        MissingMediaText: StorageOutcome.MissingMediaText,
        InvalidMediaReference: StorageOutcome.InvalidMediaReference,
        TooManyMedia: StorageOutcome.InvalidBody,
        UnknownMedia: StorageOutcome.UnknownMedia,
        OptionsOnPicture: StorageOutcome.OptionsOnPicture);

    /// <param name="keptMedia">The media the file's saved version places; empty for a new file.</param>
    /// <returns>The first problem, or the body's media when it has none.</returns>
    public static (StorageOutcome? Problem, IReadOnlyList<ContentMediaEmbed> Embeds) CheckWritten(
        string? body,
        IReadOnlyCollection<Guid> keptMedia)
    {
        if (!StorageRules.IsValidBody(body))
        {
            return (StorageOutcome.InvalidBody, []);
        }

        var images = ContentBodyMedia.Images(ContentMarkdown.Parse(body!)).Select(ContentBodyMedia.MediaId);
        if (images.Any(mediaId => mediaId is not { } id || !keptMedia.Contains(id)))
        {
            return (StorageOutcome.MediaNotAllowed, []);
        }

        return CheckCopied(body);
    }

    /// <summary>A copy keeps the media of its source, which follows the same body rules.</summary>
    /// <returns>The first problem, or the body's media when it has none.</returns>
    public static (StorageOutcome? Problem, IReadOnlyList<ContentMediaEmbed> Embeds) CheckCopied(string? body)
    {
        if (!StorageRules.IsValidBody(body))
        {
            return (StorageOutcome.InvalidBody, []);
        }

        var check = ContentBodyMedia.Check(body!, StorageRules.MaximumMediaPerFile);
        return check.Problem is null ? (null, check.Embeds) : (PlacementOutcomes.Map(check.Problem), []);
    }

    public static Guid[] MediaIds(IReadOnlyList<ContentMediaEmbed> embeds) =>
        [.. embeds.Select(embed => embed.MediaId).Distinct()];
}
