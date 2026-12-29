using Microsoft.AspNetCore.Mvc;

namespace SciFiLarpNetwork.Backend.Api.Breaches;

/// <summary>
/// The session check for a hacker's own actions (SPEC-68), breached or not. The action reads the session from the
/// <see cref="Application.Breaches.CurrentHackingSession"/> request feature.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireHackingSessionAttribute() : TypeFilterAttribute(typeof(HackingSessionFilter));
