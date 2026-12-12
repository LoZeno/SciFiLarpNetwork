using Microsoft.AspNetCore.Mvc;

namespace SciFiLarpNetwork.Backend.Api.NetworkSignIn;

/// <summary>
/// The session check for character actions (SPEC-43 binding). The request's device cookie must belong to a registered
/// device, its character-session cookie to a session of that device that has not expired, the sign-in rules must still
/// let the character in with the same printing of its access card, and the device check must still open the session's
/// network; otherwise the session is ended and the request is refused before the action runs. The action reads the
/// session from the <see cref="Application.NetworkSignIn.CurrentCharacterSession"/> request feature.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class)]
public sealed class RequireCharacterSessionAttribute() : TypeFilterAttribute(typeof(CharacterSessionFilter));
