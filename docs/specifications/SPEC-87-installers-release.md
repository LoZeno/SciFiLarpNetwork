# SPEC-87: Installers and release 1.0.0

## Requirement

Each release offers an installer for every supported platform beside the archives. This row completes version 1.0.0.

Requested by the user on 2027-01-01.

## Installers in the release

- The release workflow ([SPEC-83](SPEC-83-versions-and-release-workflow.md)) builds one installer for each of `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64` and `osx-arm64`. File names follow [SPEC-16](SPEC-16-ci-build-and-packaging.md), with `installer` as the application.
- The download format keeps the installer runnable after a browser saved it: an `.exe` on Windows, an app in a `.dmg` on macOS, and a `.tar.gz` on Linux. A bare program file would lose its right to run on macOS and Linux.
- Each installer holds everything it needs: the three applications, PostgreSQL, the two certificate tools of [SPEC-23](SPEC-23-venue-https-certificates.md), every library these need that is not part of the system, such as the Visual C++ runtime on Windows, and the licence notices. It downloads nothing.
- Every release with installers still has all the `.zip` and `.tar.gz` archives of SPEC-16 (user decision of 2027-01-01). Users choose between the installer, which also updates, and doing everything by hand. The archives are a full way to install, not a fallback, and keep their own instructions for installing and updating.

## Unsigned files

Version 1.0.0 is released without signatures on Windows and macOS (user decision of 2027-01-01). Signing is future work in [SPEC-22](SPEC-22-implementation-order.md).

- The steps to allow the installer are on the release page, in the README and in a text file beside the installer, in English and Italian, as [SPEC-86](SPEC-86-installer-wizard.md) describes.
- On some Windows 11 computers, Smart App Control may block unsigned programs with no way to allow a single one. The documentation names this as a known limit. It does not tell people to turn the protection off.
- What Windows and macOS really show is checked with the files of a release candidate, and the texts follow the result.
- The workflow is built so that signing can be added later without changing the other steps. An installation made with unsigned files can then be updated with signed ones.

### Signing Windows files later

- The [SignPath Foundation](https://signpath.org/terms) signs open source programs for free. Its form requires proof that the project is widely used or trusted, such as download numbers, articles or community discussions (seen by the user on 2027-01-01). The user applies once releases have been used and there is something to show.
- Its conditions known on 2027-01-01: an open source licence for all components, an automated build from the repository, a manual approval of each signed release, multi-factor sign-in for the team, a published signing policy, and an uninstaller for programs that install. The certificate names SignPath Foundation as the publisher.

## Linux

The checksum file covers the Linux installers. Package repositories are outside this row.

## Acceptance criteria

- All five installers and all fifteen archives are made, tested and published by the workflow, in the same release. A release that lacks any of them is not published.
- A person can start the installer on Windows, macOS and Linux, as downloaded with a browser, with only the steps on the release page.
- On every platform, the installer completes an installation with outbound internet blocked ([SPEC-21](SPEC-21-offline-intranet-operation.md)).
- An installation made from the 1.0.0-rc.1 archives can move to the 1.0.0 **archives** with its data, by documented steps. The installer does not take it over ([SPEC-85](SPEC-85-installer-engine.md)). The release page, the README and the installer say so.
- CI updates a database made by the release before, and runs the check of [SPEC-18](SPEC-18-self-hosted-deployment.md) that compares the stored read models with freshly rebuilt ones. A difference stops the release, so a forgotten rebuild is found before anyone updates.
- The README and the wiki describe both ways, the installer first and the archives after it, in the form [SPEC-17](SPEC-17-configuration-readme.md) asks, and say that the files are not signed.
- `docs/architecture/platform-support-matrix.md` records the evidence for each platform, and for each Linux distribution version.

## Verification

- CI installs, starts, updates and uninstalls with each installer on its own platform. The release page names the lowest supported versions. The Linux installers are tested on every distribution version of [SPEC-07](SPEC-07-cross-platform-support.md), in a virtual machine or a container with systemd.
- The check of the read models is shown to fail for a projection that was changed on purpose and not named for a rebuild.
- A test updates an installation from the 1.0.0-rc.1 archives to the 1.0.0 archives, and another starts the installer beside one and finds its data unchanged.
- Before `release:final`, the Windows installer is tried on a clean Windows without the Visual C++ runtime, and a computer with everything installed is restarted on each system: the web client works again with nobody touching the server.
- The user installs the last release candidate by hand on at least one computer before `release:final` is set.
