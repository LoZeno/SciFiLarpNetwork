using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;
using SciFiLarpNetwork.Backend.Application.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <param name="AccessCode">The access card's code; case, spaces and hyphens are ignored.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record SignInCredentialsRequest(
    [Required] string AccessCode,
    [Required(AllowEmptyStrings = true)] string UserName,
    [Required(AllowEmptyStrings = true)] string Password)
{
    public NewSignInCredentials ToCredentials() => new(AccessCode, UserName, Password);
}
