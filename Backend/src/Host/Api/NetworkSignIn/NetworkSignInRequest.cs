using System.ComponentModel.DataAnnotations;
using System.Diagnostics.CodeAnalysis;
using System.Text.Json.Serialization;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>Either an access code, or a username and password.</summary>
/// <param name="AccessCode">The access card's code; case, spaces and hyphens are ignored.</param>
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record NetworkSignInRequest(string? AccessCode, string? UserName, string? Password) : IValidatableObject
{
    [MemberNotNullWhen(true, nameof(AccessCode))]
    internal bool UsesAccessCode => !string.IsNullOrWhiteSpace(AccessCode);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        var hasUserName = !string.IsNullOrWhiteSpace(UserName);
        var hasPassword = !string.IsNullOrEmpty(Password);
        if (UsesAccessCode ? hasUserName || hasPassword : !hasUserName || !hasPassword)
        {
            yield return new ValidationResult("Give either an access code, or a username and password.",
                [nameof(AccessCode), nameof(UserName), nameof(Password)]);
        }
    }
}
