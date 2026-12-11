# Web feature: Network selection

**Legacy route:** `SelezioneRete.aspx`.

## Observed behavior

On first load, asks the network manager for networks available to the workstation's IPv4 address and displays their faction names.

## Product change

Device registration ([SPEC-41](../../SPEC-41-device-registration.md), changed on 2026-12-06) replaces the legacy address-based lookup. Addresses are not used to decide which networks a device may open.

## Product model

Approved with the user on 2026-12-11.

- The screen's address is `/networks`. The web client's home `/` opens it; the generic API browser of [SPEC-04](../../SPEC-04-react-typescript-spa.md) moves to `/api-browser`.
- Each network is a large tile filled with its uploaded background image, or its theme's image, with its name on a bar in the theme's base colour. The default network comes first, then the others in name order.
- When the device has exactly one enabled network, the screen opens it directly ([SPEC-43](../../SPEC-43-network-sign-in.md)).
- Picking a network opens `/networks/{code}/sign-in`. Until SPEC-43 delivers sign-in, that page shows the network's name on its background and says sign-in is not ready yet; it still runs the server's device check.
- A device with no enabled networks left says so, asks the player to find an organizer, and links to the registration screen. A load failure shows the error and **Retry**.
- Players load uploaded background images through the device check: `GET /api/v1/device/networks/{networkId}/background-image`, linked from each of the device's networks. The administrator image address stays administrator-only.

## Acceptance criteria

- Display only the networks the current device is registered for ([SPEC-41](../../SPEC-41-device-registration.md)) that are enabled. An unregistered device is sent to the registration screen instead.
- The user can select a network and proceed to its generic login flow; the server checks again, at authentication and authorization, that the device is registered for the selected network and that the network is enabled.
- A device with no enabled networks left, a load failure, and several networks have clear UI states.
- Network labels and themes are configurable and franchise-neutral.
- Networks are shown with their theme's background image and colours ([SPEC-46](../../SPEC-46-theme-backgrounds-and-colours.md)). A network's uploaded background image replaces its theme's image.
