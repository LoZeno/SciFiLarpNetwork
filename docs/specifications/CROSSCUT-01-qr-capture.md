# Cross-cutting specification: QR capture and identity/code scanning

> **Changed on 2026-12-18:** some screens read cards that print only a QR code (WEBFORM-07, WEBFORM-19, WEBFORM-20, WEBFORM-21, WEBFORM-23, WEBFORM-24 and WEBFORM-25). There the scanner keeps its text field, because a keyboard-wedge scanner types into it, but labels it **Scanner input** (Italian: **Codice dal lettore**) instead of asking players to type a code. **Use code** and server-side validation stay the same. The first of these rows to be built, [WEBFORM-19](legacy-features/webforms/WEBFORM-19-identify-item.md), added this mode to the shared scanner (`codeField="scannerInput"` of `QrCapture`), with a test that enters a code through the field. The field shows its text, because a code printed on a card is not a secret, and no message of the scanner asks players to type a code. The **Datapads** screen ([WEBFORM-18](legacy-features/webforms/WEBFORM-18-qr-datapad-reader.md)) is different: its one **Type access code** field also takes the QR code from a keyboard-wedge scanner.

> **Changed by the user on 2026-12-24:** item and substance cards also print a code to type (MANAGER-06, MANAGER-07). **Identify item** and **Identify substance** therefore have two buttons, like **Datapads**: one scans the card, and **Type code** (Italian: **Digita codice**) opens a readable **Code** field (Italian: **Codice**) with **Identify** (Italian: **Identifica**). The field also takes the QR code from a keyboard-wedge scanner. The three screens share `CodeEntry`, and their scanner has no text field of its own. WEBFORM-21, WEBFORM-23, WEBFORM-24 and WEBFORM-25 read the same cards, so they take typed codes too. Only WEBFORM-07, whose character cards print no code to type, still needs the **Scanner input** field.

> **Stated by the user on 2026-12-25:** the outside of an item or substance card can be read without scanning it. It has the QR code, the code to type, and the **description**, a public field that tells what the item, ingredient or substance looks like, not what it does. The name and the effect are inside the card or on the identification screens (MANAGER-06, MANAGER-07).

> **Changed by the user on 2026-12-27:** hacking plugs have a printed card with a QR code and a code to type ([SPEC-27](SPEC-27-hacking-plugs.md)). The start panel of a hacking challenge ([SPEC-64](SPEC-64-hacking-challenge-screen.md)) takes the plug from the camera, by typing, or from a keyboard-wedge scanner. A scan there only fills the field, because starting a challenge can spend a use of the plug.

## Legacy behavior

The Web Forms QR control initializes a jQuery `WebcamQRCode` plugin, reads from a webcam, writes decoded content to a hidden field, and submits a synthetic postback. QR scans are used for character login, character/sample analysis, item and substance identification, ingredient/component selection, and datapad lookup. A standalone add-on route is only a decode prototype.

## Recommended implementation

Create a small React/TypeScript scanner adapter with a stable application-facing result type. Evaluate `@zxing/browser` as an initial candidate for camera, image, and video decoding, subject to a maintenance, security, licensing, compatibility, and bundle-size review before adoption. Feature-detect `BarcodeDetector` only as an optional progressive enhancement, not as the only implementation: MDN labels it experimental and of limited availability. Do not select `html5-qrcode` as the sole long-term dependency without a maintenance plan: its upstream README says it is in maintenance mode and seeking new owners. Keep the adapter replaceable, pin and review dependencies, and verify upstream status again at implementation time.

## Alternatives and tradeoffs

- **Browser `BarcodeDetector` API:** no package/runtime bundle for supporting browsers and can use native detection; support/format behavior is not uniform, so it must have a fallback.
- **`@zxing/browser`:** TypeScript/JavaScript browser layer over ZXing with camera/video/image decoding and explicit start/stop controls; adds a dependency and must be checked for compatibility, maintenance, licensing, and bundle size before adoption.
- **`html5-qrcode`:** offers a higher-level UI and camera/file scanning, but its upstream currently states maintenance mode; unsuitable as the only unmaintained dependency unless the project accepts a fork/ownership plan.
- **Device scanner as keyboard input:** many USB/Bluetooth readers type the code into a focused input; this is a low-friction alternative for staffed stations, but depends on hardware and must not auto-submit unvalidated content.
- **Still-image upload/manual code entry:** camera-independent fallback; decode locally in the browser where feasible and do not upload/store images unless a separate explicit requirement exists.

## Acceptance criteria

- Camera capture starts only after explicit user action, over a secure context, and after the browser grants permission. Explain denied permission, missing camera, unsupported browser, and unreadable-code states.
- Show a camera preview and controls to stop scanning, switch available cameras, and retry. Stop media tracks and release resources on successful decode, cancellation, route change, and component disposal.
- Request the least camera capability needed (prefer environment/back camera on mobile when available); do not record, upload, or persist frames.
- Provide manual entry and optional still-image or keyboard-wedge scanner alternatives. All decoded/entered strings are untrusted and validated by the relevant server-side workflow.
- Do not put secret QR values in URLs, analytics, console logs, or error telemetry. Login QR tokens are high-entropy, short-lived, revocable, purpose-limited, and protected against replay; public character/item identifiers are not login credentials.
- Prevent duplicate decode callbacks from creating duplicate commands; display a clear result and require explicit rescan for the next item.
- Adapter contract and domain workflows are tested independently: valid payload, malformed payload, wrong-purpose payload, repeated decode, permission denial, no camera, cancellation, and route disposal.
- Benchmark reliable scan performance on the supported browsers/devices and document required HTTPS/secure-context setup.
- QR decoding libraries and scanner UI are bundled or served by the local host; decoding occurs on the device and never calls a third-party internet service. A scan succeeds on the isolated LAN with outbound internet blocked.
- Document how camera permission's secure-context requirement is met on a venue LAN without public DNS or an internet-based certificate service. Provide manual entry, keyboard-wedge scanner, or locally decoded still-image fallback on devices where browser camera access cannot be enabled.

## Phase B implementation profile

- The React client uses a replaceable TypeScript scanner adapter backed by locally bundled `@zxing/browser` 0.2.1 and its `@zxing/library` 0.23.0 peer dependency (MIT and Apache-2.0 respectively). Recheck upstream maintenance, advisories, compatibility, and production bundle impact when upgrading.
- A camera decode immediately invokes the consuming workflow callback once; the scanner does not ask for a second confirmation. The callback receives an untrusted string and the consuming workflow is responsible for submitting it to the correct server endpoint for purpose-specific validation. Manual and keyboard-wedge entry require an explicit **Use code** action; pressing Enter alone does not submit.
- Still-image decoding uses a temporary local object URL, revokes it after decoding, and never uploads or persists the image. Captured code strings are not placed in navigation URLs or logged.
- Camera capture requires a secure browser context. `localhost` is suitable only on the host device; for other venue devices, configure a local DNS name and serve the app over HTTPS with a certificate whose subject alternative name matches that name, signed by a venue-managed local CA trusted by the participating devices. This needs no public DNS or internet certificate service. Do not instruct users to bypass certificate warnings; where trusted HTTPS cannot be provisioned, use the manual, keyboard-wedge, or locally decoded image paths.
- Physical-camera performance and permission behavior still require smoke testing on the supported browser/device matrix before release, through the network sign-in scanner with a printed access card; unit tests exercise the adapter contract and lifecycle using controlled scanner fakes, and the Storybook `Scanning/QR capture` stories show each scanner state with a fake scanner.

## Reference material consulted

- MDN: [`BarcodeDetector`](https://developer.mozilla.org/en-US/docs/Web/API/BarcodeDetector) (experimental/limited availability).
- [`@zxing/browser`](https://github.com/zxing-js/browser) upstream browser-layer documentation.
- [`html5-qrcode`](https://github.com/mebjas/html5-qrcode) upstream maintenance-status notice.

The upstream documentation and npm metadata were checked on 2026-11-01; reassess project health before upgrading the dependency.
