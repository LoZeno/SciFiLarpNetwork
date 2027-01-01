# SPEC-87: Signed installers and release 1.0.0

## Requirement

Each release offers an installer for every supported platform beside the archives. Windows files are signed. This row completes version 1.0.0.

Requested by the user on 2027-01-01.

## Installers in the release

- The release workflow ([SPEC-83](SPEC-83-versions-and-release-workflow.md)) builds one installer for each of `win-x64`, `win-arm64`, `linux-x64`, `linux-arm64` and `osx-arm64`. File names follow [SPEC-16](SPEC-16-ci-build-and-packaging.md).
- Each installer holds everything it needs: the three applications, PostgreSQL, the certificate tool and the licence notices. It downloads nothing.
- The archives of release candidate 1 stay available for people who prefer them.

## Windows signing

- The user approved applying to the [SignPath Foundation](https://signpath.org/terms), which signs open source programs for free. The user applies, because the account and the agreement are theirs.
- The application form requires proof that the project is widely used or trusted, such as download numbers, articles or community discussions (seen by the user on 2027-01-01). The project has none before its first release, so the application waits until release candidates have been used and there is something to show.
- Its conditions known on 2027-01-01: an open source licence for all components, an automated build from the repository, a manual approval of each signed release, multi-factor sign-in for the team, a published signing policy, and an uninstaller for programs that install. The certificate names SignPath Foundation as the publisher. The conditions are read again when this row starts.
- The product's own Windows programs and the installer are signed. Files of other projects are not signed in our name.
- When the approval has not arrived, stop and ask the user whether to release 1.0.0 unsigned.

## macOS

- No paid Apple membership for now (user decision of 2027-01-01), so the files are not notarized. The steps of [SPEC-86](SPEC-86-installer-wizard.md) are on the release page.
- The workflow is built so that signing and notarizing can be added later without changing the other steps.

## Linux

The checksum file covers the Linux installers. Package repositories are outside this row.

## Acceptance criteria

- All five installers are made, tested and published by the workflow.
- Windows shows a valid signature on the installer and on the installed programs.
- On every platform, the installer completes an installation with outbound internet blocked ([SPEC-21](SPEC-21-offline-intranet-operation.md)).
- An installation made from the 1.0.0-rc.1 archives can move to 1.0.0 with its data, by documented steps.
- The README and the wiki describe the installer as the normal way to install, in the form [SPEC-17](SPEC-17-configuration-readme.md) asks, and name what is not signed.
- `docs/architecture/platform-support-matrix.md` records the evidence for each platform.

## Verification

- CI installs, starts, updates and uninstalls each installer on its own platform.
- The user installs the last release candidate by hand on at least one computer before `release:final` is set.
