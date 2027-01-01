# SPEC-23: HTTPS certificates for self-hosted and venue deployments

## Requirement

Provide secure HTTPS for the self-hosted application on a venue LAN, including browser camera access, without requiring a dedicated web server or continuous internet access. Operators choose either publicly trusted certificates from Let's Encrypt or a private certificate of the venue, made with Smallstep's `step` tool.

> **Changed on 2027-01-01** (approved by the user): the `step` tool replaces the `step-ca` service. `step-ca` has no Windows ARM64 build (checked at version 0.31.0), while `step` has one for every supported platform (checked at 0.31.1). One venue needs one root certificate and a few server certificates, so no certificate service has to run.

This row comes before the first release candidate because other computers cannot use the web client without it: the device and session cookies are `Secure`, and browsers give the camera only to secure pages.

## Certificate options

- **Venue certificate (`step`):** the default, and the one that works fully offline. The scripts make a root certificate for the venue, and sign a server certificate with it. Devices must trust the root before browsers accept the server ([SPEC-82](SPEC-82-certificate-page.md)).
- **Let's Encrypt:** Use a domain name controlled by the association and automated certificate issuance/renewal. DNS-01 validation is the recommended option when the host is not publicly reachable; it requires internet access to Let's Encrypt and the DNS provider during issuance and renewal, plus narrowly scoped DNS API credentials when automated. HTTP-01 is acceptable only when its public reachability requirements are met. Venue-local DNS must resolve the certificate's domain name to the host's private address during events. Do not use `.local`, an unowned domain, or a private IP address as a Let's Encrypt certificate identity. Devices need to install nothing, so this option suits players' own phones best.

The options are alternatives, not prerequisites for each other. The operator chooses the model that fits the association's domain ownership, internet availability, and ability to install trust on participant devices.

## Venue certificate

- The server certificate names every address clients use: the host's LAN address, and any names the operator adds within the root's limits below. It may also name addresses that are not in use yet, such as the next venue's.
- The root certificate lasts for years, so devices trust it once. The server certificate is shorter-lived, within the limits browsers and Apple systems accept; the limit used is recorded in this file.
- A new LAN address needs a new server certificate, not a new root. Devices keep their trust.
- Renewing and changing the address sign with the root's private key. The scripts ask for its location and password, and check that it belongs to the venue's root before they change anything. Without the key they stop and say so; they never make a new root instead.
- The root's private key is encrypted with a password the operator chooses, is readable only by administrators, and is not needed while the product runs, only to sign certificates. The documentation advises moving it to offline storage after the set-up, and bringing it, or issuing the certificate beforehand, when the next venue has another address or the certificate runs out. It is never copied to a client, and is never in a log.
- The private key of each server certificate stays on its computer. Only administrators and the user of the service that needs it can read it. Every issue, import and renewal, by either option, sets those rights again.
- The root's public certificate is kept together with its key and password. With all three, the scripts can use the same root on a new computer, for example when the server broke, and devices keep their trust. The scripts check that the key and the certificate belong together.
- Whoever holds the root's key could imitate any website to the devices that trust the root. The root is therefore limited (name constraints), when a trial shows that the supported browsers respect the limit. The documentation states the remaining risk.
- The limit is fixed when the root is made, so it leaves room for later changes: one DNS ending that the operator chooses for the venue, such as `mylarp.internal`, with every name below it, and all private IPv4 and IPv6 ranges. Another address, another computer or another name below the ending then needs no new root. Before signing, the scripts refuse a name or address outside the limit, and say which ones are allowed.
- The same root can sign a certificate for a second computer, such as a backend on its own computer. The scripts export it, with its private key and the public root certificate, as one file protected by a password, to carry over.

## Scripts

- Scripts for both options cover set-up, issuing, renewing, showing status and expiry, and making the host use the new certificate. They print the root certificate's fingerprints in every form that the devices of [SPEC-82](SPEC-82-certificate-page.md) show, SHA-256 always among them. SPEC-82 comes later and adds any form it finds missing.
- Windows uses PowerShell scripts that run on the PowerShell included in Windows. Linux and macOS use shell scripts. The documentation gives the exact command that runs a PowerShell script for that one process, because Windows does not run script files by default. Both have the same names and options, and can run without questions, because the installer calls them ([SPEC-85](SPEC-85-installer-engine.md)).
- The scripts usually run with administrator rights, while the backend and the web client host run as another user with another default data folder ([SPEC-18](SPEC-18-self-hosted-deployment.md)). They therefore accept `SCIFILARP_DATA_FOLDER` and the same data folder option as the programs, and the name of the user who runs the program. They ask for what is missing, or stop and name it when they run without questions. They show the folder and the user before they change anything. The program's user can still read and change the settings file afterwards, and can read the key.
- The scripts never take a password or other secret as an argument, because other users of the computer can see the arguments of running programs. They take it from a hidden question, from standard input, or from a file only administrators can read. They pass it to `step` and the Let's Encrypt tool in the same way.
- `step` ships with the release, so nothing is downloaded at the venue. Its licence is in the notices file ([SPEC-59](SPEC-59-licences-of-shipped-packages.md)).
- The tool for Let's Encrypt with DNS-01 is chosen in this row, runs on the oldest systems of [SPEC-07](SPEC-07-cross-platform-support.md), with its licence, platforms and DNS providers recorded. It ships with the release like `step`, and its licence is in the notices file too.

## Warning before the end

- The services have no window, so a warning in the log alone would be missed. The web client host reports the end date of its certificate, and the reason of a failed renewal, to the backend by itself: when it starts, every hour, after each renewal and when the backend can be reached again. It needs no player traffic for this.
- The report goes to an address of the backend outside `/api`. The host forwards only `/api`, so no player can send one through it. The backend accepts reports only from the proxies of [SPEC-81](SPEC-81-web-client-host.md), adds its own certificate's date, and gives both to administrators only. Until it has a report, it shows the state as unknown.
- The renewal script records its last result, with a reason free of secrets. A failed renewal appears in the same warning at once.
- When the warning starts depends on the certificate. A **venue certificate**, which a person must renew, warns from 30 days before its end. A **Let's Encrypt certificate** warns only when a renewal failed, or when its planned renewal date passed without success, a missing internet connection included. Healthy certificates therefore never warn.
- Let's Encrypt certificates get shorter over the years. The chosen tool must plan the renewal from the certificate's lifetime or from Let's Encrypt's own renewal information (ARI), never from a fixed number of days.

## Acceptance criteria

- On every supported platform, either option gives an HTTPS address that the web client, device registration and camera scanning work on.
- Scripts are safe to rerun, report errors a person can act on, and never print or commit private keys, DNS API tokens or passwords. Rerunning never replaces an existing root without a clear confirmation.
- Run with administrator rights, the scripts make a program that runs as an ordinary user from an unpacked archive use the new certificate, also after a renewal.
- The venue option works from start to finish without internet access.
- The Let's Encrypt option supports DNS-01 for a private venue host, explains the requirement for an association-controlled public domain and internet/DNS-provider access while issuing or renewing, and documents HTTP-01's public reachability constraints if offered. It does not depend on internet access during the event itself.
- Certificate names match the URL used by clients. Certificate validation is never turned off, and users are never asked to click through browser warnings.
- When a server certificate needs attention, by the rules above, the Management application shows signed-in administrators a warning with the computer, the date and what to do. The log has it too, and the status script shows the date.
- Document storage of secrets, least-privilege DNS credentials, backup and recovery of the root, renewal before an event, and what to do when a certificate expires during one.
- Document browser camera secure-context behavior, including that `localhost` only qualifies on the host device, and provide the manual/image-scanning fallback when HTTPS trust cannot be provisioned.

## Verification

- A test runs the scripts with administrator rights for a host of an ordinary user, with the data folder and the user given and with each left out.
- Tests cover the warning with a certificate close to its end, on one computer and on two, with a renewal that fails, and with a report from a computer that is not listed. A client cannot send a report through a listed host. An administrator connected directly to a backend that has just restarted sees the warning with no player call made.
- Tests cover the start of the warning for a venue certificate and for Let's Encrypt certificates of 90, 64 and 45 days.
- Tests or scripted checks cover the generated settings, the names and dates in the certificate, renewal, a changed address, a name added later, a second computer, a root brought to a new computer, a name outside the root's limit, a missing or wrong root key, a rerun, the rights on the private keys after each issue, import and renewal, the arguments of the programs started, trust by a client and work without internet, on each platform.
- Let's Encrypt is tried against its staging service. What could not be tried is named in the handoff.
- The README and wiki instructions ([SPEC-17](SPEC-17-configuration-readme.md)) cover both options, their prerequisites, set-up, renewal, problems and offline limits.

## Operational note: renewing before an offline event

Let's Encrypt works for an offline event if the host obtains or renews its certificate while it has internet access and the certificate remains valid for the event. For a host that is not publicly reachable, DNS-01 can prove control of an association-owned domain through its DNS provider; during the event, local DNS can map that same name to the host's private address. Participant devices then use the domain name in the URL and trust the publicly issued certificate without installing a private CA.

Let's Encrypt renewal does not work while fully offline: schedule it during the connected period with enough margin for retries, and monitor the expiry date. If the certificate expires before the next connection, browsers will reject it. This approach requires continued control of the domain and DNS account; the venue certificate is the alternative where those internet or public-domain dependencies are undesirable.
