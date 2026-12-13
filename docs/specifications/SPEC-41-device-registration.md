# SPEC-41: Device registration

## Purpose and scope

Every device that players use at a LARP event is registered first. Registration names the device and lists the networks it may open. After that, the device can open only those networks. The organizers decide what each device is: a public terminal, a group's internal device, or a group's public interface.

This replaces the legacy `RegistroIP` table, which mapped workstation IPv4 addresses to networks (see [MANAGER-11](legacy-features/manager-tabs/MANAGER-11-networks.md)). Addresses are no longer used to decide which networks a device may open.

This specification covers the backend, the registration screen in the web client, and the device check that every player-facing feature uses. The Management application screen that lists and unregisters devices is [SPEC-42](SPEC-42-management-registered-devices.md).

Requested by the user on 2026-12-06, during the backlog grooming after Phase D.

## Dependencies

- The network catalog, themes, and default network of [MANAGER-11](legacy-features/manager-tabs/MANAGER-11-networks.md).
- Administrator sign-in and roles of [SPEC-25](SPEC-25-administrator-authentication-authorization.md) and [SPEC-28](SPEC-28-administrator-account-management.md).
- The web client baseline of [SPEC-04](SPEC-04-react-typescript-spa.md), and the theme colours of [SPEC-46](SPEC-46-theme-backgrounds-and-colours.md).
- Remote administrator sign-in needs HTTPS ([SPEC-23](SPEC-23-venue-https-certificates.md)). Until an installer ships, development runs on one computer, with several browsers acting as separate devices, so plain loopback HTTP is enough.

## Product model

> **Changed by [SPEC-53](SPEC-53-player-hud-look.md) (2026-12-13):** the web client's device registration page uses the Blue HUD look. On the registered-device screen each network chip carries its own resolved `data-theme` instead of an inline colour, and is drawn with a bright text line.

Approved with the user on 2026-12-06.

### Devices

- A **registered device** is one browser on one computer, tablet, or phone. Two browsers on the same computer are two devices. Clearing the browser's data turns it back into an unregistered device.
- A registered device has a name and a list of one or more networks.
- The administrator types the device name when registering it, because a web page cannot read the computer's name. Names are required, are 1–64 characters after trimming, and are unique among registered devices (case- and Unicode-normalization–insensitive). Example: `LOZENO-LAPTOP Edge`. Device names are user content and are not translated.
- Registration lasts until the device is unregistered. It has no expiry date.

### How the device remembers its registration

- On registration the server creates a random device secret and sends it in a cookie marked `HttpOnly`, `Secure`, and `SameSite=Strict`, so page scripts cannot read it. The server keeps only a hash of the secret, never in event payloads, logs, URLs, or API representations.
- Every visit renews the cookie, because browsers cap cookie lifetimes at about 400 days. A device that is used regularly stays registered.
- A missing, unknown, or removed secret means the device is not registered.

### Registration screen

> **Changed by [SPEC-42](SPEC-42-management-registered-devices.md) (2026-12-10):** the device no longer asks for an administrator sign-in. It asks for a one-time registration code, issued in the Management application, and the device name; the code carries the networks. A registered device's screen shows its name and networks read-only, and its networks are changed in the Management application. The network buttons, their order, colours and hint described below are shown in the Management application's dialogs instead. The rules below are kept as the original model.

- The web client has a fixed address for the registration screen. Player navigation shows no link to it.
- An unregistered device that opens any player page is sent to the registration screen.
- The screen first asks for an administrator sign-in. Only accounts with the `administrator` role may register devices; a `reader` is refused with a clear message. The administrator session is kept in memory only, and it is signed out right after **Register** succeeds or the screen is cancelled.
- After sign-in, the screen shows:
  - a **Device name** field;
  - one large rectangular button per enabled network, filled with the colour of the network's theme. The default network comes first, then the others in name order. Each button can be selected or deselected. Several networks, including several group networks, may be selected;
  - this hint, with the default network's name in place of `{default}`:
    - English: "Public terminals should all have the {default} network selected, a group's internal devices should only have the group's network selected, and a group's public interface devices should have the {default} network and the group's network selected."
    - Italian: "Tutti i terminali pubblici devono avere selezionata la rete {default}, i dispositivi interni di un gruppo devono avere selezionata solo la rete del gruppo, e i dispositivi pubblici di un gruppo devono avere selezionate la rete {default} e quella del gruppo."
  - a **Register** button.
- For a new device, the default network is selected at the start. At least one network must be selected to register.
- When no default network exists, the hint says "the default network" ("la rete predefinita") in place of a name, and the screen shows a warning that no default network is set.
- Opening the screen on a device that is already registered shows its name and its current networks after sign-in. The administrator can change the networks and save; the device keeps its name and its secret.

### Theme colours

- Network buttons use their theme's base colour from [SPEC-46](SPEC-46-theme-backgrounds-and-colours.md).

### Device check

- Every player-facing request that opens a network checks the device: the device must be registered, and the network must be on its list and enabled. Otherwise the server refuses the request, even when the network's address was typed by hand. Client-provided network identifiers are never trusted.
- A network that is disabled stays on the device's list but is hidden and refused until it is enabled again.
- An unregistered device receives a stable Siren error that the web client turns into the registration screen. A registered device asking for a network that is not on its list receives a stable Siren error and a clear message.
- Cookie-carried requests that change state are protected against CSRF, as [SPEC-25](SPEC-25-administrator-authentication-authorization.md) requires.

### Unregistering

- Unregistering removes the device: it leaves every list, its secret stops working at once, and its name can be used again. It is not archived and cannot be restored; the device must register again.
- As every change, registering, changing networks, and unregistering are recorded as event-sourced changes attributed to the administrator, so an audit trail of who did what and when remains. The audit trail holds no device secret or hash.
- Unregistering is done from the Management application ([SPEC-42](SPEC-42-management-registered-devices.md)).

## Acceptance criteria

- An unregistered device is sent to the registration screen from any player page.
- Only administrators can register a device or change its networks; readers and anonymous callers are refused by the server, whatever the client shows.
- The screen lists enabled networks only, default first and then by name, as buttons in their theme colours, with the default selected for a new device and the hint above in English and Italian.
- Validation enforces the device name rules and at least one known, enabled network per registration.
- After registering, the device opens only its own enabled networks; the server refuses any other network, including addresses typed by hand.
- Re-opening the screen on a registered device shows its current networks and lets an administrator change them.
- The administrator session ends after registering or cancelling, and no administrator token is kept in browser storage.
- The device secret is never stored in plain text, in events, in logs, in URLs, or in API responses, and page scripts cannot read it.
- Every change is an authorized, validated, auditable event-sourced command with optimistic concurrency; a lost race returns 409 `errors.concurrentChange` and saves nothing.
- Empty network catalogs, a missing default network, a name already used, a reader account, a removed registration, and persistence failures have clear English and Italian messages.
- Everything works on an isolated local deployment with no external service.

## Verification

- xUnit tests cover the name rules and uniqueness, network validation, the role check, secret hashing, the event-sourced changes and their actors, the freed name after unregistering, and concurrency conflicts.
- API tests verify discovery, registration and network changes, refusal for readers and anonymous callers, the device check for unregistered devices, unlisted networks and disabled networks, cookie flags and renewal, and that no secret appears in responses.
- Web client tests cover the redirect to the registration screen, sign-in, the network buttons, their order and colours, selection rules, the hint with and without a default network, re-opening a registered device, sign-out after registering and cancelling, error messages, and English and Italian texts.
