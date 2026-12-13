# SPEC-42: Registered devices in the Management application

## Purpose and scope

[SPEC-41](SPEC-41-device-registration.md) lets administrators register devices and choose their networks. This specification adds a **Registered devices** screen (Italian: **Dispositivi registrati**) to the Management application, so organizers can see every registered device, change its networks, and unregister it. It also replaces the administrator password on the device's registration screen with one-time **registration codes** issued here.

Requested by the user on 2026-12-06, during the backlog grooming after Phase D.

## Dependencies

- Device registration and unregistering in the backend, from [SPEC-41](SPEC-41-device-registration.md).
- The network catalog and themes of [MANAGER-11](legacy-features/manager-tabs/MANAGER-11-networks.md), with the shared theme colours of SPEC-41.
- Administrator authorization of [SPEC-25](SPEC-25-administrator-authentication-authorization.md).

## Product model

Approved with the user on 2026-12-06:

- The screen lists every registered device in name order. Each row shows the device name, its networks, when it was registered, and which administrator registered it.
- Each network name is written in its theme colour. A disabled network is still listed, marked as disabled.
- Each row has an **Unregister** button (Italian: **Annulla registrazione**). It asks for confirmation, then removes the device as SPEC-41 describes: the device leaves the list, its secret stops working, and its name can be used again. It cannot be undone.
- Each row has an **Edit networks** button (Italian: **Modifica reti**). It opens the network buttons of SPEC-41 (enabled networks, default first, then by name, in their theme colours, with the hint) with the device's current networks selected. At least one network must stay selected; the device keeps its disabled networks. A lost race returns 409 `errors.concurrentChange` and reloads the list.
- Registering a device happens on the device itself, with a registration code (below). Changing its networks happens only here.

### One-time registration codes

Decided with the user on 2026-12-10, from the review of [PR #82](https://github.com/LoZeno/SciFiLarpNetwork/pull/82), and detailed with the user before implementation on the same day: with SPEC-41 as built, registering a device means typing a full administrator password on a player's browser, where a keyboard app, a browser extension or an onlooker can capture it. Registration codes keep administrator credentials off player devices.

- An administrator issues a **registration code** in the Management application with **Issue registration code** (Italian: **Genera codice di registrazione**). The dialog shows the network buttons of SPEC-41, with the default network selected and the hint; at least one network must be selected. The code registers a device for exactly those networks.
- A code is single-use, lasts 10 minutes, and can do only one thing: register one device. It gives no other access. It is 8 characters from the letters and digits without the look-alikes `0`, `O`, `1`, `I` and `L`, shown in two groups of four (`ABCD-EFGH`); entry ignores case, spaces and dashes. The dialog shows the code once, with its expiry and a **Copy** button.
- The device's registration screen asks for the registration code and the device name only. The server checks the code, registers the device for the code's networks, sets the device cookie (SPEC-41), and uses the code up in the same transaction. A network of the code that was disabled or deleted since it was issued is dropped; if none is left, the registration is refused.
- A registered device's screen shows its name and networks, read-only.
- Each code is attributed to the administrator who issued it, so the registration is recorded under that administrator's name.
- The code is stored only as a hash, like the device secret, and never appears in events, logs or URLs. Attempts to use codes are limited per client address, like administrator sign-in (by default 10 a minute, configurable under `DeviceRegistration:RateLimit`; an invalid value stops the server, a change applies without a restart to limits that start after it, and an invalid change while running is logged and ignored).
- The screen lists unused, unexpired codes with their networks, who issued them, and when they expire. The code text cannot be shown again. Administrators can **Cancel** a code (Italian: **Annulla**); a cancelled code is refused like a used one.
- The administrator sign-in on the device's registration screen is removed.

## Acceptance criteria

- Readers and administrators can open **Registered devices** from the advertised navigation and see every registered device with the columns above.
- Only administrators see and can use **Unregister**, **Edit networks**, **Issue registration code** and **Cancel**; the server still authorizes every request.
- Unregistering a device that another administrator already removed reloads the list and says so, without an error that suggests data was lost.
- Administrators can issue a registration code; readers cannot. A device registers with a valid code and never sees an administrator credential. An expired, used (or cancelled) or unknown code is refused with its own message, and a code cannot be used twice, even by two devices at once.
- The device's registration screen no longer asks for an administrator account or password.
- Empty lists, load failures, a lost administrator role, and persistence failures are shown clearly.
- The backend exposes the list and the unregister action as authorized MVC/Siren resources; each request is authenticated and authorized independently.
- All labels are localized in English and Italian; device and network names are shown as entered.

## Verification

- API tests cover discovery, the list for readers and administrators, unregistering, refusal for readers, and unregistering a device that is already gone; changing networks and its lost race; issuing, listing and cancelling codes, registering with a code, expired, used, cancelled and unknown codes, two devices racing for one code, and the attempt limit.
- Management-client tests cover the list and its columns, network colours and the disabled mark, the reader view without buttons, the confirmation, the reload after unregistering, editing networks, issuing a code and showing it, the unused-code list and cancelling, empty and error states, and English and Italian labels.
- Web client tests cover registering with a code, the code errors, and the read-only view of a registered device.
