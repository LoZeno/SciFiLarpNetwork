# Device registration

[SPEC-41](../specifications/SPEC-41-device-registration.md) registers each browser as a device for one or more networks. A device opens only the enabled networks on its list. [SPEC-42](../specifications/SPEC-42-management-registered-devices.md) registers devices with one-time registration codes issued in the Management application, and lists, changes and unregisters them there.

## Storage

- Each device is an event stream: `DeviceRegistered`, `DeviceNetworksChanged`, `DeviceUnregistered`. Events hold the device id, name, and network ids. `DeviceRegistered` is attributed to the administrator who issued the registration code; the other events to the signed-in administrator. They hold no secret and no hash.
- `DeviceDocument` is the inline projection. A unique index on its normalized name keeps names unique, ignoring case and Unicode form. Unregistering deletes the document, so the name is free again. It also holds the registration time and the recorded actor (the code's issuer) for the Registered devices list. Devices stored before those fields existed lack them; on start, `DeviceRegistrationBackfill` rebuilds each such device from its events, so no manual rebuild is needed.
- `DeviceSecretDocument` keeps the SHA-256 hash of the device secret, keyed by device id. It is a plain Marten document, not an event, saved and deleted in the same transaction as the device's events. A unique index on the hash finds the device.
- The secret is 32 random bytes. It goes to the browser once, in a cookie, and nowhere else: not in events, logs, URLs, or API bodies.

## Registration codes

- Each code is an event stream: `RegistrationCodeIssued` (network ids, expiry), `RegistrationCodeUsed` (device id), `RegistrationCodeCancelled`. Events are attributed to the administrator who issued or cancelled the code and hold neither the code nor its hash.
- `RegistrationCodeDocument` is the inline projection: networks, issuer, issue and expiry times, and state (unused, used, cancelled). Only unused codes that have not expired are listed.
- `RegistrationCodeSecretDocument` keeps the SHA-256 hash of the code, keyed by code id, saved in the same transaction as `RegistrationCodeIssued`. It is kept after the code is used, cancelled or expired, so a later attempt is told why it is refused.
- A code is 8 characters from `ABCDEFGHJKMNPQRSTUVWXYZ23456789` (no `0`, `O`, `1`, `I`, `L`), shown once as `ABCD-EFGH`. Entry is upper-cased and stripped of spaces and dashes before hashing. It lasts 10 minutes.
- Registering opens a session as the code's issuer, then `FetchForWriting` on the code stream at the version read, appends `RegistrationCodeUsed`, starts the device stream, and stores the device secret in one transaction. Two devices racing for one code: the loser gets `ConcurrencyException` and is told the code was used. Networks of the code that were disabled or deleted since are dropped; with none left, the registration is refused with `errors.registrationCodeNetworksUnavailable`, which asks for a new code.
- `POST /api/v1/device/registration` is limited per client address by the `device-registration` rate limit policy: 10 attempts a minute by default, set by `DeviceRegistration:RateLimit:PermitLimit` and `WindowSeconds`. Over the limit it answers 429 `errors.tooManyRegistrationAttempts` with `Retry-After`.

## Cookie

The `device` cookie is `HttpOnly`, `Secure`, `SameSite=Strict`, path `{PathBase}/api`, and lasts 400 days. Every response that confirms the device sends it again, so a device used at least once every 400 days stays registered. A request with an unknown or removed secret gets the cookie cleared.

Browsers accept `Secure` cookies from `http://localhost`, so local development needs no certificate. A venue deployment needs HTTPS ([SPEC-23](../specifications/SPEC-23-venue-https-certificates.md)).

The cookie is a bearer secret. `HttpOnly` hides it from page scripts, not from the person at the keyboard: anyone with the browser's developer tools open can copy it into another browser, which then opens the same networks. Venue and group devices should turn off developer tools with a browser policy (Chrome and Edge `DeveloperToolsAvailability` = 2, Firefox `DisableDeveloperTools`) and run in a kiosk or locked profile. A device whose secret may have been copied is unregistered and registered again ([SPEC-42](../specifications/SPEC-42-management-registered-devices.md)).

`DeviceCookieCsrfMiddleware` refuses any request that changes data, carries the cookie, and comes from another site, with 403 `errors.forbidden`. It trusts the browser's `Sec-Fetch-Site` header. When that header is missing, it compares the `Origin` host with the request host.

## API

| Request | Who | Does |
|---|---|---|
| `GET /api/v1/device` | Anyone | The device's name and its enabled networks, default first. 403 `errors.deviceNotRegistered` otherwise. |
| `GET /api/v1/device/networks/{networkId}` | Anyone | Opens one network after the device check |
| `GET /api/v1/device/networks/{networkId}/background-image` | Anyone | The network's uploaded background image after the device check; 404 `errors.notFound` when it uses its theme's image. Sent `private, no-cache`, because the address names the network, not the image, with the image id as a strong `ETag`: an unchanged image answers 304 without reading the file. |
| `GET /api/v1/device/registration` | Anyone | The current device with its enabled networks, or the `register-device` action when the browser is not registered |
| `POST /api/v1/device/registration` | Anyone, rate limited | `register-device`: `code`, `name`; sets the cookie. 409 `errors.deviceAlreadyRegistered` for a registered browser |
| `GET /api/v1/devices` | Readers | Every device in name order, with networks (disabled ones marked), registration time and issuer; links to the codes |
| `PUT /api/v1/devices/{deviceId}/networks` | Administrators | `change-device-networks`: `version`, `networkIds` |
| `DELETE /api/v1/devices/{deviceId}` | Administrators | `unregister-device`; 404 `errors.deviceRegistrationRemoved` when already gone |
| `GET /api/v1/devices/registration-codes` | Readers | Unused, unexpired codes with networks, issuer and expiry; never the code text |
| `POST /api/v1/devices/registration-codes` | Administrators | `issue-registration-code`: `networkIds`; answers the code text once with its expiry |
| `DELETE /api/v1/devices/registration-codes/{codeId}` | Administrators | `cancel-registration-code` |

Write actions are advertised only to administrators; the server still authorizes every request. A code is refused with 400 `errors.registrationCodeUnknown`, or 409 `errors.registrationCodeUsed` (used or cancelled), `errors.registrationCodeExpired` or `errors.registrationCodeNetworksUnavailable` (every network of the code was disabled or deleted).

Player endpoints that open a network use the `[RequireDeviceNetwork]` filter. It reads the `networkId` route value and refuses the request unless that network is enabled and on the device's list. The action reads the opened network from the `DeviceNetworkAccess` request feature. Network ids from the client are never trusted.

A disabled network stays on the device's list but is closed and hidden. Changing networks keeps the disabled ones.

Each network of `GET /api/v1/device` and `GET /api/v1/device/networks/{networkId}` links its uploaded background image with the `background-image` relation; a network without one has no link. The administrator image address, `GET /api/v1/network-images/{imageId}`, stays readers-only.

## Web client

Network selection (`/networks`, also opened by `/` and unknown addresses) and the network sign-in address (`/networks/{code}/sign-in`) read `GET /api/v1/device` themselves. The API browser (`/api-browser`) first calls `GET /api/v1/device` (`DeviceGate`). On every one of them, the answer `errors.deviceNotRegistered` sends the browser to `/device-registration`. See [WEBFORM-39](../specifications/legacy-features/webforms/WEBFORM-39-network-selection.md).

Network selection shows the device's enabled networks as tiles, in the server's order, each filled with its uploaded image or its theme's background. A device with one network goes straight to its sign-in address. Until [SPEC-43](../specifications/SPEC-43-network-sign-in.md), the sign-in address opens the network with `GET /api/v1/device/networks/{networkId}`, so the server's device check runs, and says sign-in is not ready yet. A code that is not on the device's list shows `errors.deviceNetworkNotAllowed`.

That screen never signs an administrator in, so administrator passwords are never typed on player devices. A new browser sees the registration code (`autocomplete="off"`) and device name fields; **Register** stays off until both are filled. A registered browser sees its name and networks, read-only, with **Continue**. If another tab registered the browser first, `errors.deviceAlreadyRegistered` reloads the screen.

## Management application

The **Registered devices** screen (`NavigationScreen.Devices`, opened from the root's `devices` link) lists devices and unused codes, each list in its own scroll area. **Issue registration code** and **Edit networks** open one network dialog (`DeviceNetworksEditorWindow`) whose buttons take their network's theme colour, the lighter theme colour with dark text when selected. The issued code shows once, in its own dialog with **Copy**. Copy uses the Avalonia clipboard, which needs the UI thread in a single-threaded apartment: `Program.Main` carries `[STAThread]`.
