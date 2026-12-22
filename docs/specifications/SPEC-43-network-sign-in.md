# SPEC-43: Network sign-in

## Purpose and scope

The legacy application had one sign-in page per network (`LoginHolonet.aspx`, `LoginFPI.aspx`, `LoginImpero.aspx`, `LoginRepubblica.aspx`), each with a hard-coded theme and network number. The product has any number of configured networks ([MANAGER-11](legacy-features/manager-tabs/MANAGER-11-networks.md)), so this specification replaces those pages with one sign-in screen in the web client that works for every network the device is registered for ([SPEC-41](SPEC-41-device-registration.md)).

It replaces [WEBFORM-27](legacy-features/webforms/WEBFORM-27-faction-login-independent-planets.md), [WEBFORM-28](legacy-features/webforms/WEBFORM-28-default-network-login.md), [WEBFORM-29](legacy-features/webforms/WEBFORM-29-faction-login-empire.md), and [WEBFORM-30](legacy-features/webforms/WEBFORM-30-faction-login-republic.md), which remain as records of the legacy behaviour.

This specification decides where and when a character may sign in, and covers signing in with a network access card ([SPEC-44](SPEC-44-network-access-cards.md)). Signing in with a username and password is added by [SPEC-45](SPEC-45-sign-in-credentials.md). Together they replace [WEBFORM-03](legacy-features/webforms/WEBFORM-03-membership-login.md) and [WEBFORM-31](legacy-features/webforms/WEBFORM-31-qr-login-prototype.md).

Requested by the user on 2026-12-06, during the backlog grooming after Phase D.

## Dependencies

- Device registration and the device check of [SPEC-41](SPEC-41-device-registration.md), and network selection of [WEBFORM-39](legacy-features/webforms/WEBFORM-39-network-selection.md).
- The networks, themes, background images, and default network of [MANAGER-11](legacy-features/manager-tabs/MANAGER-11-networks.md).
- Characters, their status, and their networks from [MANAGER-01](legacy-features/manager-tabs/MANAGER-01-players-characters.md) as changed by [SPEC-48](SPEC-48-character-networks-inboxes.md).
- Event days and registrations from [MANAGER-03](legacy-features/manager-tabs/MANAGER-03-events.md).
- Access codes of [SPEC-44](SPEC-44-network-access-cards.md), and QR capture of [CROSSCUT-01](CROSSCUT-01-qr-capture.md).

## Observed legacy behavior

- Each sign-in page cleared the session, set its theme and a fixed network number, and showed the QR reader for the character card.
- The default network accepted every character; a group network accepted only characters of that group.
- Each page also offered the simulated hacking challenge to breach that network.

## Product model

> **Changed by [SPEC-53](SPEC-53-player-hud-look.md) (2026-12-13):** sign-in and character home use the network's HUD look. Once the network is known, their loading and failure states render in its theme, sign-in's inside `NetworkScreen` and character home's inside `SignedInScreen` ([SPEC-58](SPEC-58-web-client-layout-and-navigation.md)); states before the network is resolved (network list loading or failed, network not found) use Blue.

Approved with the user on 2026-12-06.

### One screen for every network

- Each network has one sign-in address, built from its fixed code: `/networks/{code}/sign-in`. Legacy page names have no aliases.
- Network selection (WEBFORM-39) leads to it. When the device is registered for exactly one enabled network, the web client skips network selection and opens that network's sign-in directly.
- The screen shows the network's name on its uploaded background image, or on its theme's background image when it has none.
- Opening a sign-in screen ends any character session on that device.
- Of the player screens, only device registration, network selection, and sign-in offer the language selector (decided with the user on 2026-12-17). After sign-in the language is fixed: character home and every later player page has no selector. Sign-in keeps it because a device with one network skips network selection.

### Signing in with an access card

- The character scans the QR code of its network access card ([SPEC-44](SPEC-44-network-access-cards.md)) with [CROSSCUT-01](CROSSCUT-01-qr-capture.md), or types the code printed on its back. Typing is always offered, so a missing or failing camera never blocks sign-in.
- The code identifies the character. It must be the character's current code for the event of the current game day.
- The code is never put in a URL, a log, or rendered HTML, and camera frames are not kept.

### Who may sign in

- The server first applies the SPEC-41 device check: the device must be registered for the network, and the network must be enabled.
- The character must be **Active**, and its player must be Active ([MANAGER-01](legacy-features/manager-tabs/MANAGER-01-players-characters.md)).
- The character must be registered for the current game day of an event ([MANAGER-03](legacy-features/manager-tabs/MANAGER-03-events.md)). Event status (Open or Closed) does not matter; only the registered days do.
- The default network accepts every such character that has it (an NPC may not; [SPEC-48](SPEC-48-character-networks-inboxes.md)). Any other network accepts only such characters that have that network.

### Game days

- A game day does not end at midnight, because play often runs into the night. It ends at a set hour the next morning, 06:00 by default, changed by the deployment setting `Events:GameDayEndsAt`. Between midnight and that hour, the current game day is still the previous date.
- Dates and hours use the server's local time.

### Sessions

- A character session belongs to one device and one network. Opening another network means signing in again.
- The rules above are checked at sign-in and again on every request of the session. A session also ends when its game day ends, and when the access card or sign-in credentials ([SPEC-45](SPEC-45-sign-in-credentials.md)) it was opened with are replaced or removed.
- A signed-in character can sign out with **Sign out** ([WEBFORM-26](legacy-features/webforms/WEBFORM-26-end-session.md)).
- After signing in, the character goes to the character home ([WEBFORM-38](legacy-features/webforms/WEBFORM-38-character-home.md)) in the network's look.

### Refusals

- Every refusal shows the heading **CREDENTIALS: INVALID** (Italian: **CREDENZIALI: NON VALIDE**) in capital letters, with one short plain line under it giving the reason, so organizers can help at the venue. Reasons:
  - the credentials are not recognised;
  - the character cannot use this network;
  - the character is not registered for today's game day;
  - the character or its player is not Active.
- A refusal leaves no character or network context behind.

### Simulated intrusion

> **Note of 2026-12-18 (Phase F grooming):** Phase G also puts hacking on the **Computer** screen ([WEBFORM-22](legacy-features/webforms/WEBFORM-22-computer-console.md)). Whether the place on this screen stays is an open decision of [SPEC-50](SPEC-50-remote-hacking-bridges.md).

- The screen keeps a place for breaching the network. The breach itself is not part of this specification; it is added in Phase G following [CROSSCUT-03](CROSSCUT-03-server-authoritative-hacking-challenges.md) and the breach specifications.

## Decisions

Approved with the user on 2026-12-12:

- **Layout** (changed on 2026-12-17, scanning first). The network's name on a bar at the top; below it **Scan access card** (Italian: **Scansiona tessera di accesso**) as the main button, and under it **Type access code** (Italian: **Digita codice di accesso**), which is replaced by an **Access code** field and a **Sign in** button when clicked. **Scan access card** opens the shared scanner of [CROSSCUT-01](CROSSCUT-01-qr-capture.md); the camera starts only then. A scanned code signs in at once. Only one way to sign in is open at a time: opening the scanner, the access code or the username and password closes the one that was open and stops its camera (changed on 2026-12-21).
- **Refusal reasons.** Under the heading:
  - "This access code is not recognised." (Italian: "Questo codice di accesso non è riconosciuto.")
  - "This character cannot use this network." ("Questo personaggio non può usare questa rete.")
  - "This character is not registered for today's game day." ("Questo personaggio non è registrato per la giornata di gioco di oggi.")
  - "This character or its player is not Active." ("Questo personaggio o il suo giocatore non è attivo.")
- **Order.** When several reasons apply, the first in this order is shown: not recognised, not Active, not registered today, wrong network.
- **Old codes.** A replaced code, or a code of an event that has no game day today, is "not recognised".
- **Archived.** An archived character or player counts as not Active.
- **Character home.** `/networks/{code}/home` is specified in [WEBFORM-38](legacy-features/webforms/WEBFORM-38-character-home.md), which replaced the first version that said the home was not ready yet.
- **Unknown address.** A code that is not one of the device's networks shows "Network not found" ("Rete non trovata") and "This device has no network with this address." ("Questo dispositivo non ha nessuna rete a questo indirizzo."), with a link to choose another network. It does not reveal networks the device cannot open.
- **Ended session.** The character home without a valid session goes back to the sign-in screen, which says "Your session has ended. Sign in again." ("La sessione è terminata. Accedi di nuovo.")
- **Attempts.** At most 10 sign-in attempts a minute per registered device (a request without a device cookie counts by client address), so terminals behind one venue address do not share a limit; the warning names the device; changed by `NetworkSignIn:RateLimit:PermitLimit` and `WindowSeconds`. Over the limit: `errors.tooManySignInAttempts`, the code administrator sign-in already uses: "Too many sign-in attempts from this device. Wait a minute and try again." ("Troppi tentativi di accesso da questo dispositivo. Attendi un minuto e riprova.")
- **Intrusion.** Nothing is shown for it before Phase G.
- **Session cookie.** A `character-session` cookie, `HttpOnly`, `Secure`, `SameSite=Strict`, path `/api`, expiring when the game day ends. The server keeps only a SHA-256 hash of the random session token.
- **Storage.** Sessions are event-sourced: `CharacterSessionStarted` (session, token hash, character, network, device, event, access-code stream id and version, game day, expiry) and `CharacterSessionEnded` (with why it ended), attributed to the character, or to the administrator who unregistered the device. No access code or its hash is stored with them.
- **Binding.** A session counts only while it has not expired, the request comes from the same registered device, and the device check still allows its network.
- **Re-check.** Every request of a session checks the sign-in rules again (character and player Active and not archived, registered for the session's game day, the character still has the network) and that the card used is still the character's current printing, or the credentials used are still its current ones ([SPEC-45](SPEC-45-sign-in-credentials.md)). Retiring a character ends its open sessions, and printing its card again ends those opened with the card, at their next request, for good: undoing the change does not bring them back (approved 2026-12-12, PR #86 review).
- **Ending sessions.** Opening the sign-in screen sends `DELETE /api/v1/device/character-session`, which ends every session of the device and succeeds when there is none. Every sign-in attempt also ends them first.
- **API.** `POST /api/v1/device/networks/{networkId}/sign-in` with `{ "accessCode": "…" }`, behind the device check, offered as the `sign-in` action of the device's network resource. `GET /api/v1/device/character-session` returns the current session. [SPEC-45](SPEC-45-sign-in-credentials.md) adds username and password fields to the same action.
- **Error codes.** `errors.signInNotRecognised` (401); `errors.signInNotActive`, `errors.signInNotRegisteredToday`, `errors.signInNetworkNotAllowed` (403); `errors.characterSessionEnded` (401) for a missing or ended session.
- **Game-day setting.** `Events:GameDayEndsAt` is `HH:mm`, `06:00` by default; an invalid value stops the server at start-up.

## Acceptance criteria

- One sign-in screen serves every configured network through `/networks/{code}/sign-in`; an unknown code shows a clear not-found state.
- A device with one enabled network opens its sign-in directly; otherwise network selection comes first.
- A character can sign in by scanning its access card or typing its access code; a replaced code or another event's code is refused.
- The screen shows the network's name and its background image, or its theme's image.
- The server refuses sign-in unless the device check passes, the character and player are Active, the character is registered for the current game day, and the network accepts the character; client-provided network or character identifiers are never trusted.
- The game day ends at `Events:GameDayEndsAt` (default 06:00) the next morning, and sessions end with their game day.
- Opening a sign-in screen ends the previous character session on that device; a session is bound to one device and one network.
- The language selector is on device registration, network selection, and sign-in, and on no player page after sign-in.
- Every refusal shows **CREDENTIALS: INVALID** with its reason, in English and Italian, and leaves no context behind.
- Success leads to the character home in the network's look.
- No simulated intrusion is offered before Phase G.

## Verification

- xUnit tests cover the sign-in rules: Active character and player, registration on the current game day, the game-day end hour around midnight, the default and non-default network rules, disabled networks, and unregistered devices.
- API tests verify discovery, success, each refusal reason, that client-supplied identifiers are not trusted, the end of the previous session, and that a session ends with its game day.
- Web client tests cover the address per network, scanning and typing the access code, the direct path for a single-network device, the background images, the refusal heading and reasons, the redirect to the character home, and English and Italian texts.
