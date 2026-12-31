using SciFiLarpNetwork.Backend.Localization.Text;
using SciFiLarpNetwork.Backend.Domain.Hacking;
using SciFiLarpNetwork.Common.Siren;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>Builds the Siren actions that the representations of a breach have in common.</summary>
internal sealed class BreachActions(IApplicationText text)
{
    public SirenAction Post(string name, string href, string titleKey, params IReadOnlyList<SirenField> fields) =>
        new()
        {
            Name = name,
            Href = href,
            Method = "POST",
            Type = "application/json",
            Title = text.GetLocalizedText(titleKey),
            Fields = fields.Count == 0 ? null : fields
        };

    /// <summary><b>Copy to datapad</b> of one thing that is open in the breach.</summary>
    /// <param name="attachmentId">The attachment to copy instead of the message that the source is.</param>
    public SirenAction CopyToDatapad(string breachPath, HackingTarget source, Guid sourceId, Guid? attachmentId = null) =>
        Post("copy-to-datapad", $"{breachPath}/copies", "breach.copyToDatapad",
        [
            new SirenField { Name = "requestId", Type = "hidden" },
            Hidden("source", source),
            Hidden("sourceId", sourceId),
            .. attachmentId is { } id ? [Hidden("attachmentId", id)] : Array.Empty<SirenField>()
        ]);

    public SirenAction MarkDecoded(string itemPath) =>
        Post("mark-decoded", $"{itemPath}/decoding", "datapadReader.markDecoded");

    private static SirenField Hidden<T>(string name, T value) =>
        new() { Name = name, Type = "hidden", Value = SirenJson.ToElement(value) };
}
