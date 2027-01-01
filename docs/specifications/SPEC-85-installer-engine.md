# SPEC-85: Installer engine

## Requirement

One shared engine installs, updates, repairs and uninstalls the product in the same way on every platform. The wizard of [SPEC-86](SPEC-86-installer-wizard.md) is its window. A command line runs the same engine without a window, for servers and automatic tests.

Requested by the user on 2027-01-01. The user chose an own installer over the WiX toolset the same day: WiX makes Windows installers only, and the installer must look and behave the same everywhere.

## Platforms

The five platforms of [SPEC-07](SPEC-07-cross-platform-support.md). On Linux: Ubuntu and Debian, in the versions listed in the release notes. Fedora comes later. On another distribution the engine stops before changing anything and points to the archives of [SPEC-16](SPEC-16-ci-build-and-packaging.md).

## Typical set-ups

- **One computer with everything**: the default.
- **Game Master computers**: only the Management application, pointing to the main server.
- **Web client and backend on separate computers**: supported, with the backend installed first (see below).

## Installing

- The engine first makes a plan, which the user sees and accepts, and then carries it out. Checks that can fail run before the first change: rights, disk space, ports, versions and reachable addresses.
- When a step fails, the engine undoes the steps of this run and says what failed. It never removes data that existed before.
- Each installation leaves a record of its applications, versions, folders, services, users, firewall rules and certificates. Detection, updates and uninstalling use this record.
- It installs, as chosen: PostgreSQL ([SPEC-84](SPEC-84-bundled-postgresql.md)), the backend, the web client host and the Management application.
- The backend and the web client host run as services that start with the computer: a Windows service, a systemd unit or a launchd job. They run as a limited user, not as an administrator.
- Programs, settings and data live in separate folders, as [SPEC-18](SPEC-18-self-hosted-deployment.md) says.
- It runs `db-apply` with the maintenance user, and the backend runs in `Manual` mode.
- It creates the first administrator account. The account name and password reach the backend through a private channel, never through the command line or a file. The backend's `--bootstrap-admin` needs a console today, so this row adds that channel.

## Passwords

- The running backend's connection string is in its settings file, readable only by the backend's user and administrators.
- The maintenance and superuser passwords are in a separate file that only administrators (Windows) or root (Linux, macOS) can read. The services' user cannot read it. They are not kept in environment variables or the Windows registry, which more programs can read.
- No password appears in the log, the plan or the installation record.

## Addresses

- When it installs the backend or the web client host, the engine lists the computer's LAN addresses and suggests one. The user confirms or types another, because VPNs, Docker and second network cards add addresses of their own.
- On one computer the web client host reaches the backend through `localhost`. The LAN address is used for the certificate and for the address shown to players.
- Without the backend on the same computer, the engine asks for the main server's address, checks that it answers and that its version matches, and writes it in the settings. With a venue certificate, the trust step under Certificates comes before this check.
- **Change address** is a separate action, for a venue with other addresses. It issues a new server certificate and updates the settings. The root certificate stays, so devices keep their trust.
- **Renew certificate** is a separate action too. Both actions ask for the location and password of the root's private key, which may be in offline storage, and check them before the first change. Without the key they stop, and never make a new root.

## Certificates

- The engine runs the scripts of [SPEC-23](SPEC-23-venue-https-certificates.md) with the user's answers.
- A computer with only the Management application must trust the main server's root certificate, in this order:
  1. the engine fetches the root certificate from the page of [SPEC-82](SPEC-82-certificate-page.md) and shows its fingerprint;
  2. the user confirms that it matches the one on the main server. The command line takes the expected fingerprint as an option, and stops when it differs or is missing;
  3. the engine uses that root, in memory only, to check the main server and its version over HTTPS;
  4. the root is added to the computer's trusted list when the accepted plan runs.
- With Let's Encrypt, or a root that is already trusted, these steps are skipped. Certificate checks are never turned off.

## Web client and backend on separate computers

The certificate page is part of the web client, so it cannot help the computer where the web client is being installed. A file carries the trust instead:

1. The backend is installed first. The engine asks for the address of the web client's computer.
2. There it makes the venue's root, the backend's certificate and the web client's certificate. It adds the web client's address to the backend's `ForwardedHeaders:TrustedProxies`, and opens the backend's port for it.
3. It exports the file of SPEC-23, protected with a password the user chooses, and shows the backend's address to use.
4. On the web client's computer, the engine imports the file, trusts the root, checks the backend and its version, and sets up the web client host.

**Change address** on either computer updates the trusted proxy and the certificates, and makes a new file when the other computer needs one. With Let's Encrypt the file is not needed, but the trusted proxy still is.

## Firewall

- It opens the web client host's ports, and the backend's only when another computer must reach it directly. PostgreSQL's port is never opened.
- Windows: a rule for the product's programs and ports that also covers networks marked as public, since venue Wi-Fi often is. The plan says so.
- Linux: `ufw` or `firewalld` when one is active. macOS: the application firewall when it is on. With another firewall, the engine shows the ports to open.

## Updating

- The engine finds installed applications and their versions. Applications older than the installer are all updated together: versions on one computer must not differ. The user chooses only which missing ones to add.
- It refuses to replace a newer version with an older one.
- It stops the services, backs up the database and the media folder, replaces the programs, runs `db-apply` and starts the services. When this fails, it puts back the programs and the backup.
- Settings and data are kept.

## Uninstalling

- It is offered by the installer itself and in the system's usual place: the list of installed apps on Windows, and a documented command or program on Linux and macOS.
- The user chooses which applications to remove. Services, firewall rules and programs are removed with them.
- The database, media, settings, backups and certificates stay unless the user ticks their removal and confirms it a second time.
- The product's own PostgreSQL server is removed only together with the database. A server that was already there is never removed, and the product's database on it only on request.
- It offers to remove the root certificate from the computer's trusted list.

## Acceptance criteria

- Each set-up above installs, updates and uninstalls on every supported platform with no internet access.
- After installing everything on one computer, the web client opens from another computer after the steps of SPEC-82, with nothing else to configure.
- With the web client on its own computer, players behind it have separate rate limits, and API calls work without any setting made by hand.
- Changing the address without the root's key changes nothing and says what is missing.
- A failure at any step leaves the computer as it was before the run.
- Installing twice changes nothing the second time.
- The command line can do everything the window can, and reports success or failure with its exit code.
- Uninstalling with the default choices keeps all data, and a later installation finds and uses it.

## Verification

- Unit tests cover the plan for every set-up, update and removal.
- Tests cover a wrong and a missing fingerprint, a missing root key, and importing a file with a wrong password.
- The set-up with separate computers is tried with two machines or containers on one network.
- CI runs install, update and uninstall with the command line on a runner of each platform, and a forced failure at each step on at least one.
- Firewall, service and file rights are checked on the real system, not only in the plan.
