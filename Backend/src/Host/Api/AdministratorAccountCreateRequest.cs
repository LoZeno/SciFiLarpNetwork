using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api;

/// <remarks>
/// The account service checks the values, so each rule it applies returns its own error code.
/// </remarks>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record AdministratorAccountCreateRequest(
    [Required(AllowEmptyStrings = true)] string UserName,
    [Required(AllowEmptyStrings = true)] string Password,
    [Required(AllowEmptyStrings = true)] string Role);
