using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Storages;

/// <param name="FileId">The file being edited, whose pictures and videos may stay; <see langword="null"/> for a new file.</param>
/// <param name="Body">The body as typed so far.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record StorageBodyPreviewRequest(Guid? FileId, string? Body);
