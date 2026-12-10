# Device registration

[SPEC-41](../specifications/SPEC-41-device-registration.md) registers each browser as a device for one or more networks. A device opens only the enabled networks on its list.

## Storage

- Each device is an event stream: `DeviceRegistered`, `DeviceNetworksChanged`, `DeviceUnregistered`. Events hold the device id, name, and network ids, and are attributed to the signed-in administrator. They hold no secret and no hash.
- `DeviceDocument` is the inline projection. A unique index on its normalized name keeps names unique, ignoring case and Unicode form. Unregistering deletes the document, so the name is free again.
- `DeviceSecretDocument` keeps the SHA-256 hash of the device secret, keyed by device id. It is a plain Marten document, not an event, saved and deleted in the same transaction as the device's events. A unique index on the hash finds the device.
- The secret is 32 random bytes. It goes to the browser once, in a cookie, and nowhere else: not in events, logs, URLs, or API bodies.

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
| `GET /api/v1/device/registration` | Administrators | Enabled networks, the default network's name, the current device, and the action |
| `POST /api/v1/device/registration` | Administrators | `register-device`: `name`, `networkIds`; sets the cookie |
| `PUT /api/v1/device/registration` | Administrators | `change-device-networks`: `version`, `networkIds` |

Player endpoints that open a network use the `[RequireDeviceNetwork]` filter. It reads the `networkId` route value and refuses the request unless that network is enabled and on the device's list. The action reads the opened network from the `DeviceNetworkAccess` request feature. Network ids from the client are never trusted.

A disabled network stays on the device's list but is closed and hidden. Changing networks keeps the disabled ones. Unregistering is a backend command now; its API and screen come with [SPEC-42](../specifications/SPEC-42-management-registered-devices.md).

## Web client

Every page except `/device-registration` and the three test pages first calls `GET /api/v1/device` (`DeviceGate`). The answer `errors.deviceNotRegistered` sends the browser to `/device-registration`.

[SPEC-42](../specifications/SPEC-42-management-registered-devices.md) replaces this sign-in with one-time registration codes issued in the Management application, so administrator passwords are never typed on player devices. Until then, that screen signs an administrator in with the bearer flow of [administrator authentication](administrator-authentication.md), whose sign-in is limited to 10 attempts a minute per client address. The token stays in memory only. The screen signs out after registering, on **Cancel**, and when it is left. A reader is refused and signed out at once.

The screen runs on browsers that players use, so its sign-in fields ask the browser not to save the password (`autocomplete="off"` and `"new-password"`). Browsers may still offer to save it: administrators must never accept, and venue terminals should turn off password saving with a browser policy.
