# Web feature: Network selection

**Legacy route:** `SelezioneRete.aspx`.

## Observed behavior

On first load, asks the network manager for networks available to the workstation's IPv4 address and displays their faction names.

## Product change

Device registration ([SPEC-41](../../SPEC-41-device-registration.md), changed on 2026-12-06) replaces the legacy address-based lookup. Addresses are not used to decide which networks a device may open.

## Acceptance criteria

- Display only the networks the current device is registered for ([SPEC-41](../../SPEC-41-device-registration.md)) that are enabled. An unregistered device is sent to the registration screen instead.
- The user can select a network and proceed to its generic login flow; the server checks again, at authentication and authorization, that the device is registered for the selected network and that the network is enabled.
- A device with no enabled networks left, a load failure, and several networks have clear UI states.
- Network labels and themes are configurable and franchise-neutral.
- Networks are shown with their theme's background image and colours ([SPEC-46](../../SPEC-46-theme-backgrounds-and-colours.md)). A network's uploaded background image replaces its theme's image.
