# SPEC-86: Installer wizard

## Requirement

An Avalonia application guides the user through the work of the [installer engine](SPEC-85-installer-engine.md), with the same look and the same steps on Windows, Linux and macOS.

Requested by the user on 2027-01-01.

## Product model

- The wizard is one download per platform ([SPEC-87](SPEC-87-installers-release.md)) that needs nothing installed beforehand, not even .NET.
- It holds no installation rules of its own: every check and change is the engine's.
- It asks for administrator rights when they are needed, in the system's usual way.
- It uses the look of the Management application, and is in English and Italian, starting in the system's language.
- Mock-ups of the screens are approved by the user before the code is written.

## Steps

Steps that do not apply are skipped.

1. **Welcome**: language, version and licence.
2. **What to do**: install, or, when the product is there, update, back up, restore, repair, add applications, change address, renew the certificate, set up or change certificates, show the connection page or uninstall. The end date of the certificate is shown here too, with a warning by the rules of [SPEC-23](SPEC-23-venue-https-certificates.md).
3. **Applications**: one checkbox each for the backend, the web client and the Management application, all ticked for a first installation. Installed ones are shown with their version. Older ones are marked "will be updated" and cannot be unticked.
4. **Database**: set up PostgreSQL, or use a server that is there.
5. **Network**: the address players will use, or the address of another computer, named by what runs on it. A computer with only the Management application is asked for the web client's address, never the backend's. One with the web client but not the backend is asked for the backend's, and the backend's computer for the players' address and the IP address of a separate web client. The ports are shown with the address and can be changed. A taken port is named, with a free one suggested.
6. **Certificates**: a new venue certificate (the default), an existing venue root brought from another computer, a certificate file from the other computer, Let's Encrypt, or later. For a new venue certificate the step asks for the password of the root's key, typed twice, and for the venue's DNS ending. For Let's Encrypt it asks for the domain name, the DNS provider, its credentials and what the chosen tool needs for the account. The domain name then replaces the players' address of step 5, and the step says so. Before that, it explains the conditions: a domain the association controls, internet access now and at each renewal, and a DNS at the venue that points the name to this computer. For a new venue certificate it says that the password is needed again for each renewal, cannot be recovered, and that the ending cannot change without a new root. A computer with only the Management application confirms the main server's fingerprint here instead. "Later" is offered only with the web client and the backend on one computer. It says that only this computer can open the web client until **Set up or change certificates** is used. On a Mac it also names the limit of Safari when the check of [SPEC-81](SPEC-81-web-client-host.md) finds one.
7. **Administrator**: name and password of the first administrator account. Skipped when a kept database is used again.
8. **Summary**: the computer's time zone and local time, to confirm when the backend is installed, the address players will use, and everything that will change, including services, ports, folders and, for an update, where the backup goes.
9. **Progress**: the current step, and a log that can be opened and saved.
10. **Done**: the web client's address and the QR codes of the connection page, a button for the connection page, the file for the web client's computer when it is a separate one, where the root's private key is, with the advice to move it to offline storage and to keep it, its public certificate and its password for the next renewal or a new computer, what is still to do on other computers, the backup's folder after an update, a warning when the computer can go to sleep, and buttons to open the applications. Where this computer's browser does not trust the root yet, the steps to trust it come before the web client's button.

- The **connection page** is one page to print for the organizers. With a venue certificate it has two QR codes, each with its address as text, in this order: **1. New device**, which opens the certificate page over plain HTTP, and **2. Device that already trusts the certificate**, which opens the web client. A new device that starts with the second would meet a browser warning. With Let's Encrypt there is only the web client's code. The page says that Game Master computers use the web client's address, and, with a venue certificate, it has every fingerprint of the root that the scripts of [SPEC-23](SPEC-23-venue-https-certificates.md) print, each labelled with the systems that show it. It can be opened again at any time from step 2, and the command line can save it as a file.
- **Back** keeps what was typed. **Cancel** during the work undoes this run, after a question.
- When the engine finds a run that was cut short, the wizard opens with that and the offer to undo it, before step 2.
- When undoing fails, the wizard shows the reason, the backup's folder and **Retry**, and then the two ways out of SPEC-85.
- An error says what happened and what to do next, and offers **Retry** when that makes sense.

## Unsigned installer

The user decided on 2027-01-01 to release 1.0.0 without signed files ([SPEC-87](SPEC-87-installers-release.md)), so Windows and macOS stop the first start of the installer.

- They stop it before it can show a window. The steps to start and allow it are therefore on the release page, in the README and in a text file beside the installer, in English and Italian:
  - Windows: open the `.exe`, then **More info → Run anyway**;
  - macOS: open the `.dmg`, then the installer in it, then **System Settings → Privacy & Security → Open Anyway**;
  - Linux: unpack the `.tar.gz` and open the installer in it. Linux does not stop it, but the steps are given for the desktops of Ubuntu and Debian and for the terminal.
- Inside the wizard, a macOS page explains what the user may still see when opening the installed Management application, and how to allow it.
- Since macOS 15, a program that a user opens needs permission to reach other computers on the local network ([TN3179](https://developer.apple.com/documentation/technotes/tn3179-understanding-local-network-privacy), read on 2027-01-01). Services started by launchd, programs run as root and tools run from Terminal do not. The Management application on a Game Master's Mac needs it, and so may the wizard.
  - Both carry a text that says why they ask (`NSLocalNetworkUsageDescription`), in English and Italian.
  - The macOS page of the wizard names the question and the place to change the answer: **System Settings → Privacy & Security → Local Network**.
  - On macOS, when the Management application or the wizard cannot reach a server on another computer, the message names this setting as a possible reason.
- On a real Mac, the Management application is opened from Finder and connects to a server on another computer, with the permission given, refused, and after an update. Apple's note does not say whether the permission of an unsigned program outlives an update. A test from Terminal, as root or against `localhost` shows nothing.
- Whether the installed applications are stopped too is checked on a real Mac and a real Windows computer, and the texts follow the result.

## Acceptance criteria

- The same steps, texts and order appear on every platform. Differences are only those the system forces, and are listed in this file.
- Every set-up and action of SPEC-85 can be completed from the window, including "Later" followed by **Set up or change certificates**, and replacing the venue root.
- With a new venue certificate, the wizard has explained the key's password and the DNS ending before the root is made, and the last page shows where the key is. The password itself is never shown.
- An installation succeeds from the window with each default port taken.
- The conditions of Let's Encrypt are shown before its questions, and a missing one is found before the first change.
- With Let's Encrypt, the Summary, the last page and the connection page show the domain name, whatever address was chosen in step 5.
- With a venue certificate, a new device that starts from the first QR code reaches registration without a browser warning. With Let's Encrypt, one code is enough.
- The connection page shows the same fingerprints as the scripts, for every system of [SPEC-82](SPEC-82-certificate-page.md), also when it is opened again later.
- All steps work with the keyboard alone, and with a screen reader where Avalonia supports it.
- No password is shown, logged or kept after the wizard closes.
- A person who has never seen the product can install everything on one computer without the documentation.

## Verification

- Headless Avalonia tests cover the steps, skipped steps, **Back**, errors, both languages, and long Italian texts.
- Tests cannot prove what is really drawn, so the user tries the wizard by hand before the merge. The handoff names the platforms tried.
- The wiki gets an installation page with screenshots in English and Italian.
