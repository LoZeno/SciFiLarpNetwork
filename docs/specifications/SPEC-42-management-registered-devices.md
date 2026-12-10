# SPEC-42: Registered devices in the Management application

## Purpose and scope

[SPEC-41](SPEC-41-device-registration.md) lets administrators register devices and choose their networks. This specification adds a **Registered devices** screen (Italian: **Dispositivi registrati**) to the Management application, so organizers can see every registered device and unregister it. It also replaces the administrator password on the device's registration screen with one-time **registration codes** issued here.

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
- The screen only lists and unregisters. Registering a device and changing its networks happen on the device itself (SPEC-41).

### One-time registration codes

Decided with the user on 2026-12-10, from the review of [PR #82](https://github.com/LoZeno/SciFiLarpNetwork/pull/82): with SPEC-41 as built, registering a device means typing a full administrator password on a player's browser, where a keyboard app, a browser extension or an onlooker can capture it. Registration codes keep administrator credentials off player devices.

- An administrator issues a **registration code** in the Management application. A code is single-use, expires a few minutes after it is issued, and can do only one thing: register one device. It gives no other access.
- The device's registration screen asks for a registration code instead of an administrator account and password. The device sends the code with the device name and networks; the server checks the code, registers the device, sets the device cookie (SPEC-41), and uses the code up in the same transaction.
- Each code is attributed to the administrator who issued it, so the registration is recorded under that administrator's name.
- The code is stored only as a hash, like the device secret, and never appears in events, logs or URLs. Attempts to use codes are limited per client address, like administrator sign-in.
- The administrator sign-in on the device's registration screen is removed.

To confirm with the user before implementation:

- How long a code lasts (proposed: 10 minutes), and its format (proposed: 8 letters and digits, without look-alike characters, shown in groups of four).
- Whether the code also chooses the device's networks (chosen in Management when the code is issued), or the device still chooses them on its screen.
- How a registered device changes its networks: with a new code on the device, or from the **Registered devices** screen in Management.
- Whether unused codes are listed, so an administrator can cancel one.

## Acceptance criteria

- Readers and administrators can open **Registered devices** from the advertised navigation and see every registered device with the columns above.
- Only administrators see and can use **Unregister**; the server still authorizes every request.
- Unregistering a device that another administrator already removed reloads the list and says so, without an error that suggests data was lost.
- Administrators can issue a registration code; readers cannot. A device registers with a valid code and never sees an administrator credential. An expired, used or unknown code is refused with its own message, and a code cannot be used twice, even by two devices at once.
- The device's registration screen no longer asks for an administrator account or password.
- Empty lists, load failures, a lost administrator role, and persistence failures are shown clearly.
- The backend exposes the list and the unregister action as authorized MVC/Siren resources; each request is authenticated and authorized independently.
- All labels are localized in English and Italian; device and network names are shown as entered.

## Verification

- API tests cover discovery, the list for readers and administrators, unregistering, refusal for readers, and unregistering a device that is already gone; issuing codes, registering with a code, expired, used and unknown codes, two devices racing for one code, and the attempt limit.
- Management-client tests cover the list and its columns, network colours and the disabled mark, the reader view without **Unregister**, the confirmation, the reload after unregistering, empty and error states, and English and Italian labels.
