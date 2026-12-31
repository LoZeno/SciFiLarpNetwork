using Microsoft.AspNetCore.Mvc;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>
/// The check for everything inside a breached network (SPEC-68): a hacking session whose breach is open. The action reads
/// the breach from the <see cref="Application.Breaches.OpenBreach"/> request feature, and the session as with
/// <see cref="RequireHackingSessionAttribute"/>. No answer may hold a character's name, running number or identifier;
/// the display author of a news story, which can be a planted story's byline, is the one exception.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireBreachAttribute() : TypeFilterAttribute(typeof(BreachFilter));
