using SciFiLarpNetwork.Backend.Domain.NetworkSignIn;

namespace SciFiLarpNetwork.Backend.Infrastructure.NetworkSignIn;

/// <summary>What stopped holding for a session that was opened rightly.</summary>
/// <param name="Refusal">The sign-in rule, for <see cref="SignInLossKind.Refused"/>.</param>
internal sealed record SignInLoss(SignInLossKind Kind, SignInRefusal? Refusal = null);
