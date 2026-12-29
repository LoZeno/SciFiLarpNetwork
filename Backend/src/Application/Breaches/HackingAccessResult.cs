using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Application.Breaches;

/// <param name="Refusal">The sign-in rule that refused the hacker, if one did.</param>
/// <param name="Session">The new session; <see langword="null"/> after any refusal. Without a <paramref name="Refusal"/>,
/// the character has no Access Hacking.</param>
/// <param name="Token">The new session's token, sent to the device only; the server keeps its hash.</param>
public sealed record HackingAccessResult(SignInRefusal? Refusal, HackingSession? Session, string? Token);
