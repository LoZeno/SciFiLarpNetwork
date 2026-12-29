using Microsoft.AspNetCore.Mvc;

namespace SciFiLarpNetwork.Backend.Api.HackingChallenges;

/// <summary>
/// The session check for challenges, which signed-in characters and hackers both play: a hacking session (SPEC-68) when
/// the request has a live one, and otherwise a character session. The action reads the player from the
/// <see cref="Application.HackingChallenges.ChallengeActor"/> request feature.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireChallengeSessionAttribute() : TypeFilterAttribute(typeof(ChallengeSessionFilter));
