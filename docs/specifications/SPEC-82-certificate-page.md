# SPEC-82: Certificate page for devices

## Requirement

A page of the web client, open to anyone without registration or sign-in, gives a device the public root certificate of the venue, with the steps to trust it. Afterwards the device can register and use its camera to scan codes.

Requested by the user on 2027-01-01.

## Why the page comes before registration

The user's first idea was to end device registration with the certificate download. Registration needs the `Secure` device cookie, and so HTTPS that the browser already trusts. The order is therefore:

1. open the certificate page over plain HTTP;
2. install and trust the root certificate;
3. open the web client over HTTPS and register the device.

No web page can install a root certificate by itself. The user of the device always confirms it, and on iPhone and iPad must also turn on full trust in the settings.

## Product model

- The page is `/certificate`. The plain HTTP port of the web client host ([SPEC-81](SPEC-81-web-client-host.md)) opens it for every address and serves nothing else but the page's own files and the certificate. The page also works over HTTPS, and never sends an unregistered device to the registration screen.
- It uses the blue player frame, like the About page.
- It shows:
  - why the certificate is needed, in one or two sentences;
  - a button that downloads the root certificate, in the format the detected system expects;
  - a request to compare the fingerprint **that the device itself shows** for the downloaded certificate with the one on the organizers' paper, before trusting it. The page shows no fingerprint of its own, and says why: someone who can swap the certificate can also change the page;
  - the steps for the detected system, including where it shows the fingerprint, with a choice of the others: Windows, macOS, Linux, Android, iPhone and iPad. Firefox has its own steps where it needs them;
  - a link to the HTTPS address of the web client, to go on to registration.
- When the venue uses Let's Encrypt, the page says that no certificate is needed and shows only the link.
- When no certificate is set up yet, the page says so.
- Only the public root certificate is ever served. The host refuses to start when the configured file contains a private key.
- Plain HTTP cannot prove who sent the certificate, so the fingerprint matters. The documentation tells organizers to show it on paper beside this page's address and its QR code. That code is for new devices and is separate from the web client's. The documentation says how to make both for an installation from the archives, and the installer prints them ([SPEC-86](SPEC-86-installer-wizard.md)).
- For each system this row records where the fingerprint is shown, whether that is before the certificate is trusted, and which hash it uses. The scripts of [SPEC-23](SPEC-23-venue-https-certificates.md) print those same hashes for the paper, and this row adds to them any form that is missing. Where a system shows none before trusting, the steps give another check, or the documentation states the remaining risk and recommends Let's Encrypt.
- The documentation tells organizers how a player removes the certificate after the event, and recommends Let's Encrypt when players use their own phones.

## Acceptance criteria

- An unregistered device on the venue network opens the page over plain HTTP, downloads the certificate and, after the steps, opens the web client without a browser warning.
- After that, registration and camera scanning work on that device.
- Every other address on the plain HTTP port leads to this page, and `/api` is refused there.
- The fingerprint each system shows equals the one the certificate scripts print for it.
- When a different certificate is served instead, following the steps finds it out on every system that shows a fingerprint before trusting.
- All texts exist in English and Italian, and the page needs no internet access.
- The steps were followed on real devices or emulators of each listed system. Any that could not be tried is named in the handoff.

## Verification

- Web client tests cover each system, the switch between systems, Let's Encrypt, a missing certificate and both languages. Storybook shows each state ([SPEC-52](SPEC-52-storybook.md)).
- Host tests cover the plain HTTP port and the refusal of a file with a private key.
- The wiki explains the page in English and Italian.
