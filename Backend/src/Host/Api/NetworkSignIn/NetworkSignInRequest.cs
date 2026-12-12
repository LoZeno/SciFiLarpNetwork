using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <param name="AccessCode">The access card's code; case, spaces and hyphens are ignored.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NetworkSignInRequest([Required] string AccessCode);
