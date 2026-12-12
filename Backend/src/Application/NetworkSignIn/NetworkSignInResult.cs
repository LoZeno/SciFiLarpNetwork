using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Application.NetworkSignIn;

/// <param name="Refusal">Why sign-in was refused, or <see langword="null"/> when it succeeded.</param>
/// <param name="Session">The new session when sign-in succeeded.</param>
/// <param name="Token">The new session's token, sent to the device only; the server keeps its hash.</param>
public sealed record NetworkSignInResult(SignInRefusal? Refusal, CharacterSession? Session, string? Token)
{
    public static NetworkSignInResult Refused(SignInRefusal refusal) => new(refusal, null, null);
}
