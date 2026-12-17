# Network sign-in

[SPEC-43](../specifications/SPEC-43-network-sign-in.md) signs a character in to one network of a registered device ([device registration](device-registration.md)) with the access code of its network access card ([SPEC-44](../specifications/SPEC-44-network-access-cards.md)).

## Rules

- `NetworkSignInRules` (Domain) decides from a `SignInCandidate`: no candidate is `NotRecognised`, then `NotActive` (character or player not Active, or archived), then `NotRegisteredToday`, then `NetworkNotAllowed`. The device check runs first, in the `[RequireDeviceNetwork]` filter.
- `IAccessCodeService.FindAsync` finds the code's character and event for the current game day. A replaced code, or a code of an event without a day on the current game day, is not recognised.
- The character's networks are its stored networks plus the default network when it has it (every PC; an NPC unless removed).

## Game day

- `GameDays` (Domain) works in local wall-clock time: before the end hour the game day is still the previous date, and a game day ends at the end hour of the next date.
- `GameDayClock` reads `TimeProvider.LocalTimeZone`, so the server's local time zone decides. The end hour is `Events:GameDayEndsAt`, `HH:mm`, `06:00` by default; any other format stops the server at start-up. An end time skipped by a clock change moves to the first local time after the gap; a repeated one is read as standard time. The host's time zone must be the venue's (a container defaults to UTC): at start-up, `GameDayStartupLog` logs `Game days end at {hour} in the time zone {zone}; the current game day, {date}, ends at {UTC time}.`

## Sessions

- Each session is an event stream: `CharacterSessionStarted` (session, SHA-256 hash of the token, character, network, device, event, access-code stream id and version, game day, expiry) and `CharacterSessionEnded` (reason: `SignedOut`, `SignInAttempt`, `Expired`, `Refused` with the `SignInRefusal`, `CardPrintedAgain`, `NetworkClosed` or `DeviceUnregistered`). Unregistering a device ends its sessions at once. Both are attributed to the session's character, except an end caused by an administrator unregistering the device, which is attributed to that administrator. No access code or its hash is stored.
- `CharacterSessionDocument` is the inline projection, with a unique index on the token hash and an index on the device; ending a session deletes it.
- A session counts only while it has not expired, the request carries the same device's cookie, the sign-in rules still let the character in (`SignInCandidates`, `NetworkSignInRules`, for the session's event and game day), the access-code stream is still at the version used, and the device check still allows its network. `ICharacterSessionService.FindAsync` checks all but the last; every character action carries `[RequireCharacterSession]`, which runs all of them and passes the session, device and network to the action as the `CurrentCharacterSession` request feature.
- Every sign-in attempt first ends every session of the device, so a refusal leaves none behind. A session on another device is left alone.
- The token is 32 random bytes, sent once in the `character-session` cookie: `HttpOnly`, `Secure`, `SameSite=Strict`, path `{PathBase}/api`, expiring when the game day ends. Like the device cookie, it is a bearer secret.

## API

| Request | Does |
|---|---|
| `POST /api/v1/device/networks/{networkId}/sign-in` | `sign-in`: `accessCode`. Device check, then the rules. 201 with the session and the cookie; 401 `errors.signInNotRecognised`, or 403 `errors.signInNotActive`, `errors.signInNotRegisteredToday`, `errors.signInNetworkNotAllowed`, each clearing the cookie. Rate limited per device (SHA-256 of the device cookie; by client address without one) by the `network-sign-in` policy, 10 a minute by default (`NetworkSignIn:RateLimit:PermitLimit` and `WindowSeconds`); over it, 429 `errors.tooManySignInAttempts` with `Retry-After`. |
| `GET /api/v1/device/character-session` | The session: the character's title and name, the network id and code, the game day, and the expiry. 401 `errors.characterSessionEnded` when there is none; 403 `errors.deviceNotRegistered` for an unregistered device. |
| `DELETE /api/v1/device/character-session` | `end-character-session`: ends every session of the device; 204 even when there is none. |

When a device goes over the sign-in limit, the backend logs one warning per device and window, `Too many network sign-in attempts from device "{name}" at {address} on {path}; refusing them for up to {seconds} seconds.`, without the code; a request without a registered device is named by its address only. Watch the backend log for it: it points at a device guessing access codes, and the cards that may need printing again ([SPEC-44](../specifications/SPEC-44-network-access-cards.md)). Printing a card again stops new sign-ins with the old code and ends any session opened with it at that session's next request. Retiring the character or its player, unregistering it from the game day, or taking the network away does the same. The session is ended for good (`CharacterSessionEnded` with the reason), so undoing the change does not bring it back, and the backend logs `Ended character session {session} of character {character} on device {device}: {reason}.` without the token.

`GET /api/v1/device/networks/{networkId}` offers both actions and links the session with the `character-session` relation; `GET /api/v1/device` links it too.

## Web client

- `/networks/{code}/sign-in` opens the network (the device check), then submits `end-character-session`, because opening a sign-in screen signs the previous character out. A code that is not one of the device's networks shows **Network not found**.
- The screen offers **Scan access card** as the main button and **Type access code** under it, which is replaced by the **Access code** field and **Sign in** when clicked. The field, like the scanner's own code field, is a text field drawn as dots (`masked-code`, `-webkit-text-security: disc`), not `type="password"`: browsers offer to save only password fields, and a saved code on a shared terminal would sign the next person in as that character. The property is non-standard; Chromium-based browsers, Safari and Firefox 114 and later draw it (checked in Edge 159, Chromium 160 and Firefox 162). `maskedCodeInputProps` asks the browser with `CSS.supports` and falls back to `type="password"` where it cannot, so a code is never shown in clear. Terminal browsers should also run with the password manager off (Chrome and Edge `PasswordManagerEnabled` = false, Firefox `PasswordManagerEnabled` = false), next to the developer-tools policy of [device registration](device-registration.md). **Scan access card** shows the shared scanner ([CROSSCUT-01](../specifications/CROSSCUT-01-qr-capture.md)) with `showManualEntry={false}` and `startCameraOnMount`; a scanned code signs in at once.
- A refusal shows **CREDENTIALS: INVALID** with its reason; other errors show their own message.
- Success opens `/networks/{code}/home`. Until [WEBFORM-38](../specifications/legacy-features/webforms/WEBFORM-38-character-home.md), it reads `GET /api/v1/device/character-session` and shows the character's title and name in the network's look. Without a session for that network it goes back to sign-in, which then says the session has ended.
