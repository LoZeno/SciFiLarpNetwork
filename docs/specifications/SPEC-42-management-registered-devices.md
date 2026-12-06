# SPEC-42: Registered devices in the Management application

## Purpose and scope

[SPEC-41](SPEC-41-device-registration.md) lets administrators register devices and choose their networks. This specification adds a **Registered devices** screen (Italian: **Dispositivi registrati**) to the Management application, so organizers can see every registered device and unregister it.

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

## Acceptance criteria

- Readers and administrators can open **Registered devices** from the advertised navigation and see every registered device with the columns above.
- Only administrators see and can use **Unregister**; the server still authorizes every request.
- Unregistering a device that another administrator already removed reloads the list and says so, without an error that suggests data was lost.
- Empty lists, load failures, a lost administrator role, and persistence failures are shown clearly.
- The backend exposes the list and the unregister action as authorized MVC/Siren resources; each request is authenticated and authorized independently.
- All labels are localized in English and Italian; device and network names are shown as entered.

## Verification

- API tests cover discovery, the list for readers and administrators, unregistering, refusal for readers, and unregistering a device that is already gone.
- Management-client tests cover the list and its columns, network colours and the disabled mark, the reader view without **Unregister**, the confirmation, the reload after unregistering, empty and error states, and English and Italian labels.
