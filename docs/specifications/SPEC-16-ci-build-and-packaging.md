# SPEC-16: Cross-platform CI builds and packaging

## Requirement

GitHub Actions builds, tests and packs the three applications for Windows and Linux on x64 and ARM64 and for macOS on ARM64. The approved runtime identifiers are `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64`, and `osx-arm64`; 32-bit x86 and `osx-x64` are excluded by [SPEC-07](SPEC-07-cross-platform-support.md).

> **Narrowed on 2027-01-01** (backlog grooming before Phase H). This row makes the archives of the first release candidate and of every later release, also when there are installers. The release itself is [SPEC-83](SPEC-83-versions-and-release-workflow.md), and the installers are [SPEC-84](SPEC-84-bundled-postgresql.md)–[SPEC-87](SPEC-87-installers-release.md). PostgreSQL is not in the archives.

## Archives

- Fifteen archives: the backend, the web client (its host and the built files, [SPEC-81](SPEC-81-web-client-host.md)) and the Management application, each for five platforms.
- Windows archives are `.zip`; Linux and macOS archives are `.tar.gz`, which keeps files runnable (approved by the user on 2027-01-01).
- Names give the application, version, platform and format, such as `scifi-larp-network-backend-1.0.0-rc.1-linux-x64.tar.gz`.
- Each archive has one top folder with the program, everything it needs to run (.NET included), the example settings of [SPEC-18](SPEC-18-self-hosted-deployment.md), a short start guide in English and Italian, the licence and the notices file of [SPEC-59](SPEC-59-licences-of-shipped-packages.md).
- The backend's archive also holds the database program and the database user script of [SPEC-80](SPEC-80-production-schema-changes.md). The database program is in the same folder as the backend and shares its files. The backend's and the web client's archives both hold the certificate scripts and the two certificate tools of [SPEC-23](SPEC-23-venue-https-certificates.md).
- The files are not signed in the first release candidate. The start guides say what Windows and macOS will show, and how to allow everything in the archive, not only the main programs: Typst, the native libraries, the certificate tools and the scripts too. After the steps to check the archive's checksum, they give one command that removes the macOS download mark (quarantine) from the unpacked folder only, and the exact command that runs a Windows certificate script without changing the computer's PowerShell policy. **System Settings → Privacy & Security → Open Anyway** is named for a single blocked program. They also name the local network permission that macOS 15 and newer ask for the Management application, and where to change it, as [SPEC-86](SPEC-86-installer-wizard.md) describes. The application's text for that question, and its error message that names the setting, are made in this row.
- macOS on Apple silicon runs no program without at least a local (ad-hoc) signature, so the workflow checks that each macOS program has one.

## Acceptance criteria

- One workflow makes all fifteen archives with documented commands that also work on a developer's computer. The release workflow calls it, and a maintainer can run it without releasing.
- Each archive is unpacked and smoke-tested on a GitHub-hosted runner of its own platform: the database program runs `apply`, the backend starts against PostgreSQL 19, the web client host serves the web client and reaches the backend, a card is printed, and the Management application starts.
- The Linux archives are smoke-tested on every distribution version of SPEC-07, on x64 and ARM64. Versions without a hosted runner are tested in a container.
- Where a platform cannot be exercised by a hosted runner, the other evidence is documented. A missing platform fails the run and is never left out silently.
- An end-to-end browser test uses the packaged backend and web client: it follows API discovery and advertised navigation, and submits a representative Siren action.
- An offline check blocks outbound internet during a packaged smoke test, including local page assets and core API access. Nothing is downloaded when unpacking or starting ([SPEC-21](SPEC-21-offline-intranet-operation.md)).
- The workflow fails when an archive lacks its notices file.
- Secrets come from GitHub Actions secrets or an equivalent, never from workflow files.

## Verification

- The handoff links a full run with all archives and smoke tests.
- The archives are downloaded with a browser and tried by hand on a real Mac and a real Windows computer, following only the start guide: the programs start, a card is printed and the certificate scripts run. On the Mac, the Management application is opened from Finder and connects to a server on another computer. CI cannot show this, because its files carry no download mark. A system that could not be tried is named in the handoff, and the release page lists it as a known limit.
- The [platform support matrix](../architecture/platform-support-matrix.md) records the evidence for each platform, and for each Linux distribution version.
