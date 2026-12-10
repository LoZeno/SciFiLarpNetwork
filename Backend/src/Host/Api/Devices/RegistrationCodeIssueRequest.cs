using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.Devices;

/// <param name="NetworkIds">The enabled networks the code registers a device for; at least one.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record RegistrationCodeIssueRequest([Required] IReadOnlyList<Guid> NetworkIds);
