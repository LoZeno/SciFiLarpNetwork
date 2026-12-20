using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Contacts;

/// <param name="Text">The notes as typed so far.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record ContactNotesPreviewRequest(string? Text);
