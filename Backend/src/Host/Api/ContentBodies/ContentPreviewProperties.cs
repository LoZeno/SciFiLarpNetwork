namespace SciFiLarpNetwork.Backend.Api.ContentBodies;

/// <summary>A text that is still being written, as it would be shown. Nothing was saved.</summary>
public sealed record ContentPreviewProperties(IReadOnlyList<ContentBlockProperties> Blocks);
